using System.Windows.Controls;
using static Refarmed.Tools.Cheats.JourneyBook;
using static Refarmed.Tools.Cheats.JourneyPlanner;

namespace Refarmed.Tools.Cheats;

// Fluxo de presentes, desde a consulta de reações até a prévia opcional de inclusão de produtos na mochila.
internal sealed partial class Companion
{
    private int selectedGift;
    private string giftFor="";
    /// <summary>
    /// Abre o detalhe de um produto, preservando a pessoa de origem quando a consulta veio da ficha.
    /// </summary>
    private void ShowGift(string name,JourneyGift gift)
    {
        selectedGift=gift.Id;
        giftFor=name;
        JourneyPage("Item");
    }

    /// <summary>Pesquisa variantes com reação catalogada e apresenta os resultados em páginas.</summary>
    private void ItemSearch(StackPanel body)
    {
        // Agrupe as ocorrências de cada produto pelo ID para distinguir variantes com nomes semelhantes.
        var options=People.SelectMany(p=>Gifts(p.Name)).DistinctBy(g=>g.Id).OrderBy(g=>g.Name).ToArray();
        var list=new StackPanel();
        int page=0;
        void Filter(string text)
        {
            searchText=text;
            list.Children.Clear();
            var matches=options.Where(g=>MatchesItem(g,text)).ToArray();
            if(matches.Length==0) { Note(list,"Sem reação verificada para esse item."); return; }
            foreach(var gift in matches.Skip(page*12).Take(12))
                Link(list,gift.Name,()=>ShowGift("",gift));
            var row=Row(list,2);
            Link(row,"‹ Anterior",()=>{page--;Filter(text);}).IsEnabled=page>0;
            Link(row,"Próxima ›",()=>{page++;Filter(text);}).IsEnabled=(page+1)*12<matches.Length;
        }
        AddVirtualKeyboard(body,q=>{page=0;Filter(q);},searchText);
        body.Children.Add(list);
        Filter(searchText);
    }
    /// <summary>
    /// Relaciona obtenção, estoque e preferências à variante específica do produto selecionado.
    /// </summary>
    private void GiftDetails(StackPanel body)
    {
        Note(body,ItemName(selectedGift),19);
        Note(body,Obtain(selectedGift));
        if(snapshot is { } s)
        {
            Note(body,$"Com você · {s.Bag.GetValueOrDefault(selectedGift)}   Guardado · {s.Storage.GetValueOrDefault(selectedGift)}"+
                (s.InventoryComplete ? "" : " (leitura parcial)"));
        }
        if(giftFor!="")
        {
            var g=Gifts(giftFor).Single(x=>x.Id==selectedGift);
            Note(body,giftFor+" · "+reactions[g.Reaction]);
            if(snapshot!=null && GiftNotice(giftFor,g.Reaction,snapshot) is {Length:>0} notice) Note(body,notice);
            Link(body,"‹ Voltar à ficha",()=>JourneyPage("Ficha"));
            // O ovo de evento da Popuri (0x125) é apenas consultável. A sessão repete essa restrição no envio.
            if(g.Id>0 && g.Id!=0x125 && snapshot!=null && profile?.CanGiveJourneyGifts==true)
                Link(body,"Cheat opcional · preparar 1 unidade",()=>PreviewRound([new(giftFor,g,"Individual","")]));
        }
        Link(body,"Buscar outro item",()=>JourneyPage("Itens"));
        var people=People.Select(p=>(p.Name,Item:Gifts(p.Name).FirstOrDefault(g=>g.Id==selectedGift)));
        // Ausência de reação documentada não significa neutralidade. Liste apenas as pessoas com uma ficha para este item.
        foreach(var group in people.Where(x=>x.Item!=null).GroupBy(x=>x.Item!.Reaction).OrderBy(g=>g.Key))
        {
            Note(body,reactions[group.Key],17);
            var row=Row(body,3);
            foreach(var person in group) Link(row,person.Name,()=>OpenPerson(person.Name));
        }
        Note(body,"Fontes · "+GiftSource+" · "+ItemSource,12);
    }

    /// <summary>
    /// Mostra a distribuição dos presentes por visita e permite confirmar manualmente uma entrega.
    /// </summary>
    private void GiftRound(StackPanel body)
    {
        var options=Row(body,2);
        Link(options,"Por personagem",()=>JourneyPage("Pessoas"));
        Link(options,"Por item",()=>JourneyPage("Itens"));
        if(snapshot is not { } s) {Note(body,"A rodada de presentes requer uma Jornada com partida ativa.");return;}
        Note(body,$"Mochila · {s.FreeSlots} de {s.Capacity} espaços livres");
        if(s.Options.GiftBack) Note(body,"Devolução ativa · a rodada evita pessoas no limite de pontos. Presentes negativos ainda são aceitos.");
        if(journal?.IngredientReservations.Count>0) Note(body,"A rodada respeita suas reservas em Economia.");
        if(!s.InventoryComplete) Note(body,"Estoque parcial. Confira os armários e a geladeira antes de obter novos itens.");
        if(plan.Gifts.Count==0) { Note(body,"Não há entregas pendentes em locais acessíveis agora. Confira as fichas e a agenda.");return; }
        Note(body,"Cada unidade fica reservada uma vez nesta lista. A reserva não altera o inventário.");
        // Limite a prévia aos espaços livres. Itens já reservados na mochila ou no depósito não precisam ser criados.
        var missing=plan.Gifts.Where(g=>g.From is "Obter" or "Conferir estoque").Take(s.FreeSlots).ToArray();
        if (missing.Length>0 && profile?.CanGiveJourneyGifts==true)
            Link(body,$"Cheat opcional · prévia para {missing.Length} vaga(s)",()=>PreviewRound(missing));
        foreach (var group in plan.Gifts.GroupBy(g=>g.Place))
        {
            Note(body,group.Key,18);
            foreach(var p in group)
            {
                Link(body,$"{p.Person} · {p.Gift.Name} · {p.From}",()=>ShowGift(p.Person,p.Gift));
                Note(body,p.Gift.Obtain,13);
                var row=Row(body,2);
                Link(row,"Ver ficha",()=>OpenPerson(p.Person));
                Link(row,"Marcar entrega",()=>
                {
                    if (journal is not { } h || snapshot==null) return;
                    // A entrega é diária por destinatário e independe do produto ou de como foi obtido.
                    var key=DayKey(h,"gift/"+p.Person);
                    if (!h.IsDone(key)) h.Toggle(key,"Presente · "+p.Person);
                    Replan(true);
                });
            }
        }
    }
    /// <summary>Guarda o contexto da partida junto à proposta de ocupação dos espaços livres.</summary>
    private void PreviewRound(GiftPlan[] items)
    {
        if (snapshot==null || journal==null || items.Length==0) return;
        batchPreview=(snapshot,items,lastRestore);
        JourneyPage("Confirmar");
    }

    /// <summary>
    /// Revalida a prévia antes do envio e confere na mochila o resultado do lote após a resposta da sessão.
    /// </summary>
    private void ConfirmRound(StackPanel body)
    {
        Link(body,"‹ Voltar aos presentes",()=>{batchPreview=null;JourneyPage("Presentes");});
        // Uma escolha individual não depende das recomendações do planejador. Toda prévia,
        // inclusive individual, exige conferir a mochila, as vagas e o histórico de restauração.
        if(batchPreview is not { } batch || snapshot==null || batch.Preview.BagToken!=snapshot.BagToken ||
            batch.Items.Any(i=>i.From!="Individual" && (GiftAtCap(i.Person,snapshot) ||
                snapshot.Facts.GetValueOrDefault("gifted:"+i.Person))) ||
            batch.Restore!=lastRestore || batch.Items.Length>snapshot.FreeSlots)
        {
            Note(body,"A rodada, a partida ou o estoque mudou. Refaça a prévia.");
            return;
        }
        Note(body,$"Incluir {batch.Items.Length} presente(s) em espaços vazios",18);
        foreach(var p in batch.Items) Note(body,p.Person+" · "+p.Gift.Name);
        Note(body,"Esse cheat altera a mochila. A entrega continua manual e nenhum item será substituído.");
        if (game==null || profile?.CanGiveJourneyGifts!=true || ExactFor(game)?.LiveReady!=true || pendingLive!=null)
        {
            Note(body,pendingLive!=null ? "Aguarde o comando anterior." : "Inicie pelo complemento com Vulkan e um perfil compatível. Você ainda pode obter os itens normalmente.");
            return;
        }
        Link(body,"Confirmar inclusão",()=>RunIntegrated(()=>
        {
            // A leitura periódica pode invalidar a proposta após desenhar o botão. Confira a prévia
            // vigente e consuma-a antes de enviar para impedir uma segunda confirmação.
            if (game is not { } target || batchPreview is not {} current || current!=batch ||
                pendingLive!=null || current.Restore!=target.JourneyRestores) return;
            batchPreview=null;
            int[] ids=batch.Items.Select(p=>p.Gift.Id).ToArray();
            DrawJourney();
            var command=target.PrepareJourneyGifts(batch.Preview,ids);
            SubmitLive(target,command,"Presentes",()=>
            {
                var after=target.ReadJourney();
                // Uma restauração pode ocorrer enquanto se aguarda a resposta. Valide o número
                // de vagas e o aumento de cada produto, contando presentes repetidos no lote.
                if (after==null || target.JourneyRestores!=batch.Restore ||
                    after.FreeSlots!=batch.Preview.FreeSlots-ids.Length ||
                    ids.GroupBy(i=>i).Any(g=>after.Bag.GetValueOrDefault(g.Key)!=batch.Preview.Bag.GetValueOrDefault(g.Key)+g.Count()))
                    throw new InvalidOperationException("Não foi possível confirmar a rodada completa. Confira a mochila antes de continuar.");
                nextJourneyRead=0;
                JourneyTick();
                if (integratedTab=="Jornada" && journeyView=="Confirmar") JourneyPage("Presentes");
            });
            giftSentAt=Environment.TickCount64;
            integrated?.SetStatus("Aguardando a confirmação da mochila…");
        }));
    }
}
