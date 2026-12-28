using System.Buffers.Binary;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;

/// <summary>Exercita o decodificador da Jornada com uma imagem sintética e leituras repetíveis de seus
/// campos.</summary>
internal static class JourneyReadingChecks
{
    /// <summary>Valida previsões, mudanças na mochila e preparação de presentes sem depender de um processo
    /// do jogo.</summary>
    internal static void Run()
    {
        JourneyPortChecks.Run();
        var ram = new byte[PortProfile.RamSize];
        // A edição de amanhã e a prevenção contínua de tempestades são caminhos separados. A chuva
        // comum deve ser preservada.
        var weatherField=Catalog.LiveFields.Single(f=>f.Address==Catalog.Weather);
        foreach (uint value in new uint[]{0,1,2,3,4})
        {
            var write=GameFields.Prepare(weatherField,value,(_,_)=>0).Single();
            if(write.Address!=0x7AD02 || write.Bytes.Length!=2 || BinaryPrimitives.ReadUInt16LittleEndian(write.Bytes)!=value)
                throw new InvalidDataException("O comando deve escrever somente a previsão de amanhã.");
            foreach(var options in new[]{Storms.Hurricane,Storms.Blizzard,Storms.Both})
            {
                var settings=new EffectSettings(Storms:options);
                bool skip=value==3 && options!=Storms.Blizzard || value==4 && options!=Storms.Hurricane;
                if(settings.AvoidStorm(value)!=skip) throw new InvalidDataException("Evitar tempestades alterou clima comum.");
            }
        }
        // Desfazer duas edições no mesmo dia deve restaurar a primeira previsão, respeitando a sessão e a
        // data.
        var sunny=new GameSession.Forecast(0,5,0,0,1);
        var rain=GameSession.ForecastChange.Confirm(null,sunny,1)!;
        var snow=GameSession.ForecastChange.Confirm(rain,rain.Applied,2)!;
        if (snow.Original!=0 || GameSession.ForecastChange.Confirm(snow,snow.Applied,0)!=null ||
            GameSession.ForecastChange.Confirm(rain,rain.Applied with {Day=6},3)?.Original!=1 ||
            GameSession.ForecastChange.Confirm(rain,rain.Applied with {Timeline=2},3)?.Original!=1)
            throw new InvalidDataException("Desfazer previsão cruzou a virada de dia ou carregamento.");
        void Set(int address, int value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(ram.AsSpan(address), unchecked((ushort)value));
        byte[] Read(int address, int size) => ram.AsSpan(address, size).ToArray();
        void Flag(int id) => ram[0x6C870 + id / 8] |= (byte)(1 << (id % 8));
        JourneySnapshot Sample() => JourneyReading.Decode(Read, "sessão") ??
            throw new InvalidDataException("A amostra válida da Jornada foi recusada.");
        // Uma recusa deve acontecer ao preparar o lote, antes de qualquer alteração na imagem sintética.
        void Reject(JourneySnapshot preview, int[] ids, string session = "sessão")
        {
            try { JourneyReading.PrepareGifts(preview, ids, Read, session, []); }
            catch (InvalidOperationException) { return; }
            throw new InvalidDataException("Um lote inválido passou pelas verificações da Jornada.");
        }
        static void Expect(bool condition, string what)
        {
            if (!condition)
                throw new InvalidDataException($"Falhou a leitura da Jornada de {what}.");
        }

        // Use o último dia do inverno e uma quantia acima de 65.535 G para conferir índices e larguras.
        Set(Catalog.Year, 1);
        Set(Catalog.Day, 29);
        Set(Catalog.Season, 3);
        Set(0x70CF6, 6);
        Set(Catalog.Time, 380);
        Set(0x7AD00, 2);
        Set(Catalog.Weather, 4);
        Set(0x71A7E, 1);
        Set(0x71A80, 10);
        Set(Catalog.Money, 502);
        Set(Catalog.Money + 2, 1);
        Set(Catalog.Stamina, 125);
        Set(Catalog.Fatigue, 2);
        Flag(0x1B);
        Set(0x7AFAE, -1);
        Set(0x71CCA, -1);
        var start = Sample();
        Expect(start is { Year: 2, Season: 3, Day: 30, Minute: 380, Weekday: 6, Weather: 2, Tomorrow: 4,
            PlayerBirthdaySeason: 1, PlayerBirthdayDay: 11, Money: 66038, Stamina: 125, Fatigue: 2 },
            "calendário e jogador");
        Expect(start is { ToWater: null, ToHarvest: null, FarmScore: 0, Married: false, Engaged: false },
            "fazenda fora de cena e família");
        // Passe do estado sem compromisso ao noivado e depois ao casamento, verificando indicadores
        // independentes.
        Set(0x71CCA, 3);
        Expect(Sample() is { Engaged: true, Married: false }, "noivado");
        ram[0x6C873] = 0;
        Flag(0x41);
        Flag(0x1C);
        Flag(0x22);
        Flag(0x53);
        Set(0x7AFAE, 0);
        Set(0x7AFB0, 3);
        Set(0x7AFB8, 1);
        // Combine uma pretendente, um familiar e um duende para cobrir os três formatos de registro de
        // afeição.
        Set(0x767A0 - 4, 3);
        Set(0x767A0, 65535);
        Set(0x767A0 - 4 + 30, 0x400);
        Set(0x76220 + 36 * 468, 36);
        Set(0x76222 + 36 * 468, 250);
        Set(0x7A638, 0x176);
        Set(0x7A638 + 22, 175);
        Set(0x70D06, 2);
        Set(0x70D08, 3);
        Set(0x70D0A, 2);
        Set(0x70D0C, 1);
        Set(0x70D30, 1 << 11);
        // Complete os componentes da nota máxima antes de testar a exclusão de registros e dados inválidos.
        for (int i = 0; i < 64; i++)
            Set(0x71318 + 22 * i, 0xAD + i);
        Set(0x712BC, 10);
        Set(0x71A6C, 0x200);
        Set(0x759E4, 0x106);
        Set(0x759FA, 253);
        Set(0x75AD4, 0x15F);
        Set(0x75AEA, 255);
        for (int i = 0; i < 10; i++)
            Set(0x742EC + 180 * i, 0x109);
        for (int i = 0; i < 20; i++)
            Set(0x749F4 + 184 * i, i < 7 ? 0x162 : 0x165);
        Set(0x71A84, 25);
        Set(0x71A90, 15);
        Set(0x70EC2, 17);
        var full = Sample();
        Expect(full is { FarmScore: 100, Recipes: 64, Berries: 10, MysticBerry: true, Married: true, Engaged: false }
            && full.Affection["Karen"] == 65_535 && full.Affection["Chef"] == 175 && full.Affection["Bebê"] == 250
            && !full.Affection.ContainsKey("Ann") && full.Facts["rivalMarried:Ann"] && full.Facts["talked:Karen"]
            && full.Facts["fishedBerry"] && full.Values["chickens"] == 10 && full.Values["cows"] == 7
            && full.Values["sheep"] == 13 && full.Values["basket"] == 1, "nota, afeição e eventos");
        Expect(full.Values["tool:axe"] == 4 && full.Values["tool:watering-can"] == 4 &&
            full.Values["tool:hammer"] == 1 && full.Values["tool-id:17"] == 1, "ferramentas");
        // Uma galinha reservada reduz a nota. Uma contagem impossível de frutas invalida o cálculo inteiro.
        Set(0x742EC + 0x36, 1 << 9);
        Expect(Sample().FarmScore == 99, "exclusão de galinha reservada");
        Set(0x712BC, 11);
        Expect(Sample() is { Berries: null, FarmScore: null }, "nota indisponível com fruta inválida");

        // Repita o mesmo item na mão, mochila, geladeira e armário para testar as somas por origem.
        Set(0x71A8A, 0x41);
        Set(0x71AC0, 0x41);
        Set(0x71AC4, 7);
        Set(0x70D42, 0x41);
        Set(0x70D46, 9);
        Set(0x71042, 0x41);
        Set(0x71046, 12);
        var small = Sample();
        Expect(small is { Capacity: 2, FreeSlots: 1, InventoryComplete: true } && small.Bag[0x41] == 8
            && small.Storage[0x41] == 21, "pilhas, mão, geladeira e armário");
        // Recuse lotes sem espaço, de outra sessão, com itens inválidos ou com o ovo de missão.
        Reject(small, [0x41, 0x42]);
        Reject(small, [], "sessão");
        Reject(small, [0x41], "outra sessão");
        Reject(small, [0x125]);
        Reject(small, [0]);
        Reject(small, [0xFFFF]);
        Reject(small, [1]);
        Set(Catalog.Bag, 1);
        Reject(small, [0x41]);
        var medium = Sample();
        Expect(medium is { Capacity: 4, FreeSlots: 3 }, "mochila média");
        Reject(medium, [0x122, 0x41, 0x125]);
        // O relógio pode avançar sem invalidar uma prévia se o dia e os itens permanecerem iguais.
        Set(Catalog.Time, 400);
        List<LiveEntry> checks = [];
        // A prévia em grupo precisa reservar espaços distintos até quando duas unidades têm o mesmo
        // identificador.
        var gifts = JourneyReading.PrepareGifts(medium, [0x122, 0x41, 0x41], Read, "sessão", checks);
        Expect(gifts.Count == 3 && gifts[0].Address == 0x71AC6 && gifts[1].Address == 0x71ACC &&
            gifts[2].Address == 0x71AD2 && gifts[0].Bytes.AsSpan().SequenceEqual(new byte[] { 0x22, 1, 0, 0, 1, 0 })
            && gifts[1].Bytes[0] == 0x41 && Sample().BagToken == medium.BagToken, "prévia sem efeitos colaterais");
        // Mude isoladamente a ocupação, a quantidade, o estoque e a data entre a prévia e a confirmação.
        Set(0x71AC6, 0x43);
        Reject(medium, [0x41]);
        Expect(checks.Any(e => !Read(e.Address, e.Expected.Length).AsSpan().SequenceEqual(e.Expected)),
            "proteção contra mudança entre a prévia e o executor");
        Set(0x71AC6, 0);
        Set(0x71AC4, 8);
        Reject(medium, [0x41]);
        Set(0x71AC4, 7);
        Set(0x71046, 11);
        Reject(medium, [0x41]);
        Set(0x71046, 12);
        Set(Catalog.Day, 0);
        Reject(medium, [0x41]);
        Set(0x9C180, 0x8000);
        Set(Catalog.Bag, 2);
        Expect(Sample() is { Capacity: 8, FreeSlots: 7, InventoryComplete: false }, "geladeira ampliada");
        Set(Catalog.Bag, 3);
        Expect(JourneyReading.Decode(Read, "sessão") is null, "mochila inválida");
        Set(Catalog.Bag, 0);
        Set(Catalog.Time, 1440);
        Expect(JourneyReading.Decode(Read, "sessão") is null, "horário inválido");
        DailyReadings();
        Console.WriteLine("Verificações de leitura da Jornada, rotina diária e prévia de presentes concluídas.");
    }

    /// <summary>Reproduz as evidências de interação, coleta e depósito que alimentam o checklist
    /// automático.</summary>
    private static void DailyReadings()
    {
        var ram = new byte[PortProfile.RamSize];
        void Set(int address, int value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(ram.AsSpan(address), checked((ushort)value));
        void Word(int address, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(ram.AsSpan(address), value);
        JourneySnapshot Sample(FarmOverlay? farm = null) =>
            JourneyReading.Decode((address, size) => ram.AsSpan(address, size).ToArray(), "dia", farm)
                ?? throw new InvalidDataException("Leitura diária recusada.");
        static void Expect(bool condition, string what)
        {
            if (!condition)
                throw new InvalidDataException("Leitura diária incorreta para " + what);
        }

        // Uma amostra sem animais ou objetos carregados não deve produzir falsas tarefas pendentes.
        var empty = Sample();
        Expect(!empty.Facts.ContainsKey("dogHeld") && !empty.Facts.ContainsKey("horseCalled") &&
            !empty.Facts.ContainsKey("barnFed") && !empty.Facts.ContainsKey("hensFed") &&
            !empty.Facts.ContainsKey("fishFed") && !empty.Values.ContainsKey("watered") &&
            !empty.Values.ContainsKey("spawn:88"), "ausência de dados");

        // Alterne os bits do mesmo registro para detectar inversões entre os indicadores de presente e
        // conversa.
        const int karen = 0x7679C;
        Set(karen, 3);
        Set(karen + 30, 0x200);
        var gift = Sample();
        Expect(gift.Facts["gifted:Karen"] && !gift.Facts["talked:Karen"], "apenas presente, conforme friendpage");
        Set(karen + 30, 0x400);
        var talk = Sample();
        Expect(talk.Facts["talked:Karen"] && !talk.Facts["gifted:Karen"], "apenas conversa, conforme friendpage");
        Set(0x759E4, 0x106);
        Set(0x75AD4, 0x15E);
        Set(0x759E4 + 52, 0x22);
        Set(0x75AD4 + 52, 4);
        var pets = Sample();
        Expect(pets.Facts["dogGrown"] && pets.Facts["dogTrained"] && pets.Facts["dogCalled"] &&
            !pets.Facts["dogHeld"] && pets.Facts["horseBrushed"] && !pets.Facts["horseCalled"] &&
            !pets.Facts["horseGrown"], "chamado do cão e escova no potro");
        Set(0x759E4 + 52, 4);
        Set(0x75AD4 + 52, 2);
        pets = Sample();
        Expect(!pets.Facts["dogCalled"] && pets.Facts["dogHeld"] && pets.Facts["horseCalled"] &&
            !pets.Facts["horseBrushed"], "cão devolvido ao chão e cavalo chamado");

        // Use uma galinha e um pinto, uma vaca no celeiro e uma ovelha no terreno para isolar as
        // condições de cuidado.
        const int coop = 0x742EC, barn = 0x749F4;
        Set(coop, 0x109);
        Set(coop + 48, 4);
        Set(coop + 180, 0x10A);
        Set(barn, 0x162);
        Set(barn + 22, 30);
        Set(barn + 48, 5);
        Set(barn + 52, 8);
        Set(barn + 184, 0x165);
        Set(barn + 184 + 48, 1);
        Set(barn + 184 + 180, 7);
        Set(0x712F8, 0x101);
        var chores = Sample();
        Expect(chores.Values["hens"] == 1 && !chores.Facts["hensFed"] && chores.Values["barnAnimals"] == 2 &&
            !chores.Facts["barnFed"] && chores.Values["woolSheep"] == 1 && chores.Values["milkCows"] == 0 &&
            !chores.Facts.ContainsKey("cowsMilked"), "pintos, fome no pasto e tentativa de ordenha sem leite");
        Set(0x7130E, 1);
        Set(barn + 52, 0x16);
        Set(barn + 184 + 52, 7);
        Set(0x75854 + 98 * 4, 0xA2);
        Set(0x759E0, 1);
        Word(0x70D30, 0x04000400);
        chores = Sample();
        Expect(chores.Facts["hensFed"] && chores.Facts["barnFed"] && chores.Facts["barnBrushed"] &&
            chores.Facts["barnTalked"] && chores.Values["milkCows"] == 1 && !chores.Facts["cowsMilked"] &&
            chores.Facts["beehive"] && chores.Facts["honeyTaken"] && chores.Values["fish"] == 1 &&
            chores.Facts["fishFed"], "alimentação, cuidados, colmeia e último espaço do lago");
        Set(barn + 52, 0x1E);
        Set(barn + 184 + 180, 0);
        Set(0x759E0, 0);
        Word(0x70D30, 0x400);
        chores = Sample();
        Expect(chores.Facts["cowsMilked"] && chores.Values["woolSheep"] == 0 &&
            !chores.Facts["fishFed"] && !chores.Facts["honeyTaken"], "ordenha, tosquia e indicadores limpos");

        // A presença na mina depende do par mapa e área. A sala sem escavação compartilha o mapa de Inverno.
        Word(0xA0464, 0x000C000B);
        Set(0x71A8A, 0x58);
        var field = Sample(new([FarmTile.Growing | FarmTile.Watered, FarmTile.Empty], 0, 0));
        Expect(field.Values["watered"] == 1 && field.Values["inHand"] == 0x58 && field.Facts["inMountain"] &&
            field.Values["area"] == 12 && !field.Facts["inMine"], "campo regado, mão e localização");
        Word(0xA0464, 0x00440043);
        Expect(Sample().Facts["inMine"], "mina da cachoeira");
        Word(0xA0464, 0x00380037);
        Expect(Sample().Facts["inMine"], "mina de inverno");
        Word(0xA0464, 0x00420037);
        Expect(!Sample().Facts["inMine"], "sala sem escavação");

        // Cada grupo guarda um endereço de início e uma quantidade. Os objetos ocupam 24 bytes na
        // tabela sintética.
        const int runs = 0x7A5C4, table = 0x4ED04;
        void Run(int group, int start, int length)
        {
            Word(runs + group * 4, 0x80000000u + (uint)(table + start * 24));
            Set(runs + 76 + group * 2, length);
        }
        void ObjectAt(int index, int area, int id, int flags)
        {
            Set(table + index * 24, area);
            Set(table + index * 24 + 2, id);
            Set(table + index * 24 + 4, flags);
        }
        Run(0, 0, 4);
        Run(11, 125, 13);
        Run(12, 138, 11);
        Run(13, 149, 9);
        Run(16, 175, 10);
        // Distribua variantes por várias áreas e estações, com uma parte das unidades já recolhida.
        ObjectAt(1, 1, 0x57, 0x4A9);
        ObjectAt(134, 52, 0x5D, 0x14AE);
        ObjectAt(144, 12, 0x5D, 0x14AF);
        ObjectAt(146, 12, 0x58, 0x4A3);
        ObjectAt(147, 12, 0x58, 0x4A2);
        ObjectAt(148, 12, 0x58, 0x4A2);
        ObjectAt(157, 13, 0x5C, 0x4A8);
        ObjectAt(175, 4, 0x122, 0x49F);
        ObjectAt(176, 1, 0xE8, 0x49E);
        var spring = Sample();
        Expect(spring.Values["spawn:88"] == 3 && spring.Values["picked:88"] == 2 &&
            spring.Values["spawn:93"] == 2 && spring.Values["picked:93"] == 1 &&
            spring.Values["spawn:87"] == 0 && spring.Values["eggsLeft"] == 1, "coleta parcial na primavera");
        Set(Catalog.Season, 2);
        var fall = Sample();
        Expect(fall.Values["spawn:88"] == 0 && fall.Values["picked:88"] == 0 &&
            fall.Values["spawn:87"] == 1 && fall.Values["picked:92"] == 1, "coleta do outono");
        // Um objeto que ultrapassa o fim da imagem invalida as contagens dependentes daquela tabela.
        Word(runs, 0x801FFFFC);
        Expect(!Sample().Values.ContainsKey("eggsLeft") && !Sample().Values.ContainsKey("spawn:88"),
            "ponteiro além do limite, sem ler memória externa");

        // Duas unidades a 50 G explicam um saldo de 100 G. Remover uma delas sem alterar o saldo torna
        // a lista inconclusiva.
        Set(0x711F8, 100);
        Expect(!Sample().Facts["binKnown"], "saldo sem lista de envio");
        Set(0x9C828, 100);
        Set(0x9C830, 0x58);
        Set(0x9C834, 2);
        Word(0x6C858, 0x8004B1A4);
        Set(0x4B1A4 + 40 * 0x58 + 18, 50);
        var shipment = Sample();
        Expect(shipment.Facts["binKnown"] && shipment.Values["bin:88"] == 2 &&
            shipment.Values["shippingGold"] == 100, "saldo reconciliado com item e preço reais");
        Set(0x9C834, 1);
        Expect(!Sample().Facts["binKnown"] && !Sample().Values.ContainsKey("bin:88"), "lista parcial");
        Set(0x711F8, 0);
        Expect(Sample().Facts["binKnown"] && !Sample().Values.ContainsKey("bin:88"), "caixa já paga");
    }
}
