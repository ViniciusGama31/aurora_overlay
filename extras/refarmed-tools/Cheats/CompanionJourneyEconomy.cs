using System.Windows.Controls;
using static Refarmed.Tools.Cheats.JourneyBook;
using static Refarmed.Tools.Cheats.JourneyPlanner;

namespace Refarmed.Tools.Cheats;

// A tela separa o dinheiro em mãos, o pagamento do caixote e o valor estimado dos excedentes.
internal sealed partial class Companion
{
    private int economyPage;
    private PortOptions? checkedOptions;
    private long nextOptionsReview;
    private bool changedOptions;

    /// <summary>
    /// Limita as consultas ao arquivo de configuração para sinalizar opções alteradas desde a conexão.
    /// </summary>
    private bool OptionsPending(PortOptions options)
    {
        // Reavalie imediatamente ao trocar a sessão. Na mesma sessão, releia o arquivo a cada três segundos.
        if(!ReferenceEquals(checkedOptions,options) || Environment.TickCount64>=nextOptionsReview)
        {
            checkedOptions=options;
            changedOptions=options.ChangedSinceConnection(PortOptions.Load(port));
            nextOptionsReview=Environment.TickCount64+3000;
        }
        return changedOptions;
    }

    /// <summary>
    /// Monta saldo, projeções e reservas locais com a tabela de preços correspondente às opções da partida.
    /// </summary>
    private void EconomyView(StackPanel body)
    {
        if(snapshot is not { } s || journal is not { } h)
        {
            Note(body,"Escolha a Jornada desta partida para acompanhar a economia e guardar suas reservas.");
            Link(body,"Escolher Jornada",()=>JourneyPage("Jornadas"));
            return;
        }
        var o=s.Options;
        var v=s.Values;
        string Gold(long value)=>value.ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))+" G";
        // O saldo zero é válido. Mostre indisponibilidade apenas quando o campo não foi lido.
        string Balance(string key)=>v.TryGetValue(key,out int value) ? Gold(value) : "indisponível";
        Note(body,"Em mãos · "+Gold(s.Money),19);
        if (o.Warning.Length>0) Note(body,o.Warning);
        if (OptionsPending(o))
            Note(body,"O launcher mudou desde a conexão. Reinicie o jogo para usar as novas opções.");
        if(o.PriceKnown) Note(body,o.HardMode ?
            "Difícil · venda a 70% por unidade. Compras por tabela custam 50% a mais." :
            "Normal · preços base dos itens.");
        Note(body,"Estação · entrou "+Balance("income")+" · saiu "+Balance("expenses"));
        if(v.TryGetValue("income",out int income) && v.TryGetValue("expenses",out int expenses))
            Note(body,"Resultado da estação · "+Gold(income-expenses));
        Note(body,"No caixote · "+Balance("shippingGold")+" a receber");
        if(s.Facts.GetValueOrDefault("basket"))
            Note(body,v.TryGetValue("basketItems",out int count) ?
                $"Cesta · {count}/30 · {Balance("basketGold")} antes do depósito" : "Cesta · saldo indisponível");
        if(v.TryGetValue("shippingGold",out int pending) && pending>0)
        {
            if(s.Facts.GetValueOrDefault("binKnown"))
                foreach(var (key,amount) in v.Where(p=>p.Key.StartsWith("bin:")))
                    Note(body,$"{amount} × {StockName(int.Parse(key[4..]))}",13);
            else Note(body,"Conteúdo parcial ou não confirmado. Só o valor do caixote foi considerado.",13);
            // O valor da cesta ainda não foi enviado ao caixote. Somá-lo anteciparia uma venda não confirmada.
            Note(body,"Após o pagamento previsto · "+Gold(Math.Min(9_999_999L,s.Money+(long)pending)));
        }
        if(h.SavingsTarget>0)
            Meter(body,"Meta de "+Gold(h.SavingsTarget)+" · "+(s.Money>=h.SavingsTarget ? "alcançada" :
                "faltam "+Gold(h.SavingsTarget-s.Money)),Math.Min(s.Money,h.SavingsTarget),h.SavingsTarget);
        else Note(body,"Definir meta de economia",17);
        var goal=Row(body,3);
        void Target(int amount)
        {
            if(journal!=h || snapshot==null) return;
            // A meta é uma preferência do histórico. Alterar esse limite não altera o dinheiro da partida.
            h.SavingsTarget=Math.Clamp(amount,0,9_999_999);
            Replan(true);
        }
        Link(goal,"−1.000",()=>Target(h.SavingsTarget-1000)).IsEnabled=h.SavingsTarget>0;
        Link(goal,"+1.000",()=>Target(h.SavingsTarget+1000)).IsEnabled=h.SavingsTarget<9_999_999;
        Link(goal,"Limpar meta",()=>Target(0)).IsEnabled=h.SavingsTarget>0;

        Note(body,"Estoque e reservas",18);
        var stock=Estimate(s,h,plan).OrderBy(x=>StockName(x.Item),StringComparer.CurrentCultureIgnoreCase).ToArray();
        if(stock.Any(x=>x.Price>0))
            Note(body,"Venda possível dos excedentes · "+Gold(stock.Sum(x=>x.Proceeds)));
        if(!s.InventoryComplete || stock.Any(x=>x.Count>0 && x.Price==0))
            Note(body,"Estimativa parcial. Só entram os itens lidos com preço de venda conhecido.",13);
        Note(body,"Prioridade · ingredientes reservados → presentes da rodada → venda do excedente. Nenhum item é movido ou vendido.",13);
        int missing=stock.Sum(x=>x.Missing), gifts=plan.Gifts.Count(g=>g.From is "Obter" or "Conferir estoque");
        if(missing>0 || gifts>0)
            Note(body,$"Pendências · {missing} unidade(s) para reservas e {gifts} presente(s) para obter ou conferir.");
        Link(body,"Revisar presentes",()=>JourneyPage("Presentes"));
        if(stock.Length==0) Note(body,"Sem itens identificados.");
        const int size=6;
        int pages=Math.Max(1,(stock.Length+size-1)/size);
        // O jogador pode consumir o último item de uma página enquanto consulta o estoque.
        economyPage=Math.Clamp(economyPage,0,pages-1);
        if(pages>1)
        {
            var controls=Row(body,3);
            Link(controls,"‹ Anterior",()=>{economyPage--;DrawJourney(true);}).IsEnabled=economyPage>0;
            Note(controls,$"{economyPage+1}/{pages}");
            Link(controls,"Próxima ›",()=>{economyPage++;DrawJourney(true);}).IsEnabled=economyPage+1<pages;
        }
        foreach(var item in stock.Skip(economyPage*size).Take(size))
        {
            Note(body,$"{StockName(item.Item)} ×{item.Count} · {item.Gifts} para presentes",15);
            Note(body,$"Reserva · {item.Reserve}   Livre · {item.Surplus}"+
                (item.Price>0 ? $" × {Gold(item.Price)}" : " · sem cotação"),13);
            if(item.Missing>0) Note(body,$"Faltam {item.Missing} para completar a reserva.",13);
            var row=Row(body,3);
            void Reserve(int amount)
            {
                // Uma ação de uma página antiga não pode alterar o estoque reservado em outra Jornada.
                if(journal!=h || snapshot==null) return;
                if(amount<=0) h.IngredientReservations.Remove(item.Item);
                else h.IngredientReservations[item.Item]=Math.Min(amount,9999);
                // A nova reserva pode retirar um item da rodada. Exija outra prévia antes de preencher a mochila.
                batchPreview=null;
                Replan(true);
            }
            Link(row,"−1",()=>Reserve(item.Reserve-1)).IsEnabled=item.Reserve>0;
            Link(row,"+1",()=>Reserve(item.Reserve+1)).IsEnabled=item.Reserve<Math.Min(9999,item.Count);
            Link(row,"Liberar",()=>Reserve(0)).IsEnabled=item.Reserve>0;
        }
        Note(body,"Opções lidas ao conectar",17);
        Note(body,$"Relógio · {(o.Clock24 ? "24 h" : "12 h")} · {(o.ClockMinutes ? "minuto a minuto" : "de 10 em 10 minutos")}");
        Note(body,$"Ritmo configurado · {o.ClockSpeed}% · ritmo nominal com dificuldade · {o.ClockRate:P0}");
        Note(body,o.CropWalk ? "Passagem livre pela plantação." : "Preserve corredores entre os canteiros.");
        if(o.HardMode) Note(body,"Difícil · gasto de energia em dobro e ganhos de relacionamento reduzidos.");
        if(o.SpriteHire && o.PriceKnown)
        {
            Note(body,$"Cada duende · 7 dias por {Gold(o.SpriteWeekCost)} ou 30 dias por {Gold(o.SpriteMonthCost)}");
            Note(body,$"Velocidade dos duendes · {o.SpriteSpeed}× · habilidade configurada · nível {o.SpriteSkill}");
            Link(body,"Ver ficha do Chef",()=>OpenPerson("Chef"));
        }
        foreach(var (key,name) in new[]{("fridge","Geladeira maior"),("bed","Cama de casal")})
        {
            if(s.Facts.GetValueOrDefault(key+"Delivered")) Note(body,name+" · entregue");
            else if(v.TryGetValue(key+"Due",out int due)) Note(body,name+" · entrega prevista em "+DateLabel(due));
            else if(s.Facts.GetValueOrDefault(key+"Offer")) Note(body,name+" · oferta de hoje na TV");
        }
        var active=new List<string>();
        if(o.PetStats) active.Add("dados dos pets");
        if(o.DogFollow) active.Add("cachorro acompanha");
        if(o.HorseTown) active.Add("cavalo na vila");
        if(o.FestivalWool) active.Add("lã para o festival");
        if(o.GiftBack) active.Add("devolução sem ganho");
        if(o.ShopCount) active.Add("quantidades nas lojas");
        if(o.ShipOpen) active.Add("caixote acessível");
        if(o.BagStack) active.Add("pilhas na mochila");
        if(o.SwapItem) active.Add("troca de itens");
        if(active.Count>0) Note(body,string.Join(" · ",active),13);
    }

    /// <summary>Mantém o identificador à vista para diferenciar produtos ainda sem nome no guia.</summary>
    private static string StockName(int id)=>ItemName(id) is "Item desconhecido" ? $"Item {id}" : ItemName(id);
}
