using System.Buffers.Binary;

namespace Refarmed.Tools.Cheats;

// Coleta do mapa da fazenda. Animais em movimento e terreno estático têm cadências de atualização distintas.
internal sealed partial class GameSession
{
    private readonly FarmTrail trail = new();
    private long nextTerrain;
    private long nextAnimal;
    private long trailGeneration;
    private uint? trailSerial;
    /// <summary>
    /// Descarta a trilha e permite novas leituras imediatas depois de mudança de contexto ou alteração do
    /// terreno.
    /// </summary>
    internal void ClearSurvey() { trail.Reset(); nextTerrain=nextAnimal=0; }
    /// <summary>
    /// Publica a amostra somente se quadro, área e estado permanecerem estáveis durante a consulta.
    /// </summary>
    internal FarmSurvey? ReadSurvey()
    {
        if (!profile.CanUseJourney || !SupportsFarmOverlay || LocalCoop || !OverlayPlayable())
        {
            if (!Alive || JourneyAtTitle || LocalCoop) trail.Reset();
            return null;
        }
        ObserveTimeline(Frame);
        long now=Environment.TickCount64;
        for (int attempt=0;attempt<2;++attempt)
        {
            ulong frame=Frame;
            uint? serial=SaveStateSerial;
            // A trilha pertence à linha temporal observada. Voltar a um estado anterior invalida as posições
            // antigas.
            if (serial!=trailSerial || trailGeneration!=JourneyRestores)
            {
                trail.Reset();
                trailSerial=serial;
                trailGeneration=JourneyRestores;
            }
            int area=(int)Read(0xA0466,2);
            int season=(int)Read(Catalog.Season,2), day=(int)Read(Catalog.Day,2), year=(int)Read(Catalog.Year,2);
            // A chave de dia usa quatro estações de trinta dias. Minutos ficam separados para
            // identificar retrocessos no mesmo dia sem invalidar o terreno a cada avanço do relógio.
            int date=(year*4+season)*30+day;
            int minute=(int)Read(Catalog.Time,2);
            if (minute>=1440 || day>=30 || season>3 || year>999) return null;
            if (now<nextAnimal && trail.Current is {} last && area==last.Area &&
                last.Date==date && minute==last.Minute) return last;

            var id=Convert.ToHexString(ReadBytes(ram+0x71A00,16))+Convert.ToHexString(ReadBytes(ram+0x70D18,16));
            var previous=trail.SameDay(id,date,minute) ? trail.Current : null;
            bool fresh=area==1 && (previous is not { InField:true, Field:not null } || now>=nextTerrain);
            SurveyField? field=null;
            FarmPoint? player=null;
            if(area==1)
            {
                field=fresh ? SampleTerrain(season,minute) : previous?.Field;
                var point=FarmPoint.FromWorld(unchecked((int)Read(0x71B00,4)),unchecked((int)Read(0x71B08,4)));
                if(point.Plausible) player=point;
            }
            // Uma leitura contígua cobre os dois grupos de criação, o cachorro e o cavalo.
            const int start=0x742EC;
            byte[] records=ReadBytes(ram+start,0x75AD4+240-start);
            byte[] feed=ReadBytes(ram+0x712F8,32);
            int food=feed.AsSpan(22).Count((byte)1);
            bool ride=(Read(0x71A6C,4)&0x100)!=0;
            bool reserve=Options.FestivalWool && season==2 && day is >=13 and <=20;
            var animals=new List<FarmResident>(32);
            void Add(int address,int length,int index,bool fed)
            {
                var animal=FarmSurveyReader.ReadAnimal(records.AsSpan(address-start,length),index,area,minute,ride,fed,reserve);
                if(animal!=null) animals.Add(animal);
            }
            Add(0x759E4,240,0,false);
            Add(0x75AD4,240,0,false);
            // Para as aves, distribua as vagas com ração somente entre as que ainda precisam comer.
            // No celeiro, cada animal já possui um índice correspondente no vetor de comedouros.
            for(int i=0;i<10;i++)
            {
                int offset=i*180;
                bool needs=BinaryPrimitives.ReadUInt16LittleEndian(records.AsSpan(offset))==0x109 &&
                    BinaryPrimitives.ReadUInt16LittleEndian(records.AsSpan(offset+48))==4 &&
                    (BinaryPrimitives.ReadUInt32LittleEndian(records.AsSpan(offset+52))&0x02000701)==0;
                bool fed=needs && food>0;
                if(fed) food--;
                Add(start+offset,180,i,fed);
            }
            for(int i=0;i<20;i++) Add(0x749F4+i*184,184,i,feed[i]==1);
            var (label,basket)=BasketSurvey(area);
            int tomorrow=(int)Read(Catalog.Weather,2);
            // Descarte o conjunto inteiro antes de tocar na trilha ou renovar prazos do cache.
            // Assim, a tentativa seguinte não herda posições de uma transição de área.
            if (serial!=SaveStateSerial || area!=Read(0xA0466,2) || frame!=Frame || !OverlayPlayable()) continue;
            // Atualizar o terreno com menos frequência reduz o volume de leitura sem atrasar os animais na
            // mesma proporção.
            if(fresh) nextTerrain=now+850;
            nextAnimal=now+150;
            return trail.Publish(new(id,date,minute,area,player,field,animals,label,basket,tomorrow));
        }
        return null;
    }

    /// <summary>Resolve as tabelas da cena antes de pedir a decodificação do cultivo externo.</summary>
    private SurveyField? SampleTerrain(int season,int minute)
    {
        const int bytes=FarmOverlay.ItemCount*FarmOverlay.ItemSize, stages=FarmOverlay.GrowthCount*FarmOverlay.GrowthSize;
        if (RamPointer(0x6C858,bytes) is not int items || RamPointer(0x6C864,stages) is not int growth) return null;
        return SurveyField.Decode(ReadBytes(ram+OutdoorWatering.FieldAddress,OutdoorWatering.FieldSize),
            ReadBytes(ram+items,bytes),ReadBytes(ram+growth,stages),season==3,minute);
    }

    /// <summary>Distingue cesta em mãos, posição externa confirmada e localização desconhecida.</summary>
    private (string Label,FarmPoint? Point) BasketSurvey(int area)
    {
        if((Read(0x70D30,4)&0x800)==0) return ("Cesta ainda não adquirida",null);
        uint count=Read(0x712C0,2), value=Read(0x712C0+52,4);
        string summary=count<=30 ? $"Cesta · {count}/30 · {value:N0} G" : "Cesta · conteúdo indisponível";
        if(Read(0x71A8A,2)==0x64) return (summary+" · em mãos",null);
        const int header=0x7A5C4, group=18;
        if(Read(header+76+group*2,2)==2 && RamPointer(header+group*4,48) is int ptr &&
            Read(ptr+2,2)==0x64 && (Read(ptr+4,4)&1)!=0 && Read(ptr,2)==1)
        {
            var pt=FarmPoint.FromWorld(unchecked((int)Read(ptr+8,4)),unchecked((int)Read(ptr+16,4)));
            if(area==1 && pt.Plausible) return (summary+" · no terreno",pt);
        }
        return (summary+" · posição não confirmada",null);
    }
}
