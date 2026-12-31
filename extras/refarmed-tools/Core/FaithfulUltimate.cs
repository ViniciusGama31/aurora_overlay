namespace Refarmed.Tools;

public static partial class FaithfulCatalog
{
    /// <summary>
    /// O desafio tem uma agenda inicial, alterações expressas na primavera e vários dias sem instrução
    /// própria. A tabela de mineração, os saldos projetados e o epílogo não são ações para marcar.
    /// </summary>
    private static void Ultimate(Book b)
    {
        b.Season(1, 0);
        b.Edit("36", "Pausas na fonte", "Ao chegar a 50 de fadiga, o guia recomenda passar uma hora na fonte.",
            "Regras do desafio", note: true);
        b.Edit("49", "Mineração sem cesto", "O guia simula saídas às 6h40, 8h, 9h20, 10h40, 12h, 13h20, 14h40 e 16h. Intercale banhos. Os 320 G por viagem são uma estimativa.",
            "Referência de mineração", note: true);
        b.Edit("91", "Mineração com cesto", "Priorize prata ou melhor. A tabela sugere pares de viagens às 6h40, 9h20, 12h20 e 15h20, com pausas. A previsão de 640 G por viagem não é garantida.",
            "Referência de mineração", note: true);
        b.Include("211");

        // A antiga ficha 212a reunia compras diferentes e tinha uma única condição de posse. Para não
        // dar baixa na ração por engano, ambas ganham chaves próprias. Só a ave pode usar a leitura.
        b.Step("212a-chicken", 2, "Obter a primeira galinha", "Vá à granja às 11h. O texto também menciona a apresentação de Popuri.", "chickens>=1", at: 660);
        b.Step("212a-feed", 2, "Comprar três porções de ração", "Confirme a compra na granja separadamente. Ter uma galinha não comprova a compra da ração.", at: 660);
        b.Include("212b 212c 216a 216b 217a 217b 222 227 232 233 234 240a 240b");
        b.Edit("240c", "Referência de receita", "A referência de 25 mil G até o dia 14 ajuda a planejar a passagem da mina para o campo. É uma previsão de receita, não o saldo em mãos.",
            "Primavera 7", note: true);
        b.Include("245a");
        b.Edit("245b", "Se ocorrer o encontro na cachoeira", "O guia sugere responder sobre a fazenda ou a vida amorosa.", "Primavera 8", last: 8, note: true);
        b.Include("251 258 263a 263b 268 270 275-13 275-14 275b 281a 281b-15 281b-23 281c-15 281c-16 284-16 284-23");
        b.Include("290-17 290-18 290-21 290-22 290-25 290-26 295 300a 300b 305 310 316 328 346");
        b.Edit("352-27", "Conferir a primeira safra de repolho", "A primeira colheita é uma previsão. Venda o lote caso tenha amadurecido.", "Colheita prevista");
        b.Include("352-28 352-29 352-30 352b");
        b.Edit("355", "Chegar a dez vacas", "A compra do gado e da forragem é orçada em 61 mil G.");
        b.Step("355-feed", 29, "Alimentar as dez vacas", "Forneça forragem antes de voltar à colheita.");
        b.Include("360a 360b");
        b.Edit("361", "Reservar 3.600 G para o verão", "Reserve esse valor para os pacotes de milho, tomate e cebola.", "Meta da estação");

        const string initial = "Agenda diária inicial";
        b.Daily("hens", "Alimentar as galinhas", "Depois da compra, forneça a ração antes das 17h.",
            "hens", Needs.Hen, until: 1020, section: initial);
        b.Daily("eggs", "Incubar ovos quando necessário", "Verifique a incubadora se houver ovos disponíveis.", needs: Needs.Eggs, until: 1020, section: initial);
        b.Daily("mine", "Fazer as viagens à mina", "Distribua as idas à mina entre os demais compromissos. No festival, encerre mais cedo.", to: 12, until: 1020, section: initial);
        b.Daily("forage", "Coletar alimentos", "Faça a coleta antes das 17h.", until: 1020, section: initial);
        b.Note("192-flowers", 2, "Oportunidade com Karen", "Se a encontrar e tiver flores, o guia sugere oferecer duas Moondrops.", 30, initial);
        b.Daily("supplies", "Repor os suprimentos em falta", "Se necessário, reforce principalmente a reserva de ração.", until: 1020, section: initial);
        // O próprio guia antecipa a rega no dia 10 para a melhoria. Dias 11 e 12 ficam sem o regador.
        b.Daily("water", "Regar depois das 17h", "Depois das entregas, regue os canteiros.", "water", to: 9, start: 1020, section: initial);
        b.Daily("water", "Regar antes da ferraria", "Antecipe a rega antes de entregar o regador.", "water", from: 10, to: 10, section: "Primavera 10");
        b.Daily("water", "Regar depois das 17h", "Após recuperar o regador, regue o campo e os novos lotes.", "water", from: 13, start: 1020, section: "Agenda inicial e primavera 13");
        b.Daily("sticks", "Cortar os galhos restantes", "Depois das 17h, retire os galhos enquanto houver algum no terreno.", start: 1020, section: initial);
        b.Daily("logs", "Cortar troncos", "Comece fora da fazenda, onde os troncos reaparecem.", from: 6, section: "Primavera 6");
        b.Daily("rocks", "Remover as rochas grandes", "Se ainda houver rochas grandes, use a marreta. O guia estima três noites para concluir.",
            from: 9, to: 11, section: "Primavera 9");
        b.Note("270-focus", 13, "Mudança de prioridade", "Cuide dos cultivos durante o dia e corte madeira nas horas livres. A mineração antes das 17h deixa de ser exigida.", 30, "Primavera 13");

        // Verão e outono não têm bloco próprio de tarefas diárias. Não repetir automaticamente a
        // agenda inicial da primavera, a rotina de outros níveis ou o calendário do ReFarmed.
        b.Season(1, 1);
        b.Include("503 509a-1 509a-2 509a-3 509b 514 520 526 532 535-9 535-20 535-29 535b 541a 541b 546 552");
        b.Step("503-animals", 1, "Cuidar dos animais e fazer a coleta", "Termine os cuidados e a coleta antes de ir à praia.");
        b.Step("509-water", 2, "Regar as sementes", "Regue os canteiros que acabou de plantar.");
        b.Note("509-mine", 2, "Mina opcional", "Se sobrar tempo, o texto recomenda reforçar o caixa minerando.", 3);
        b.Include("563a 563b 569 575 581 590a 590b");
        b.Edit("658", "Balanço do verão", "O saldo projetado pelo guia é de 234.370 G. Confira o valor real no jogo.", "Estimativa financeira", note: true);

        b.Season(1, 2);
        b.Include("702 707-8 707-17 707-26");
        b.Edit("713", "Conferir o utensílio de 5.000 G", "A referência o chama de micro-ondas. Confira a oferta do programa antes de encomendar.");
        b.Include("719 722 728 739 745");
        b.Note("702-fish", 1, "Pesca no tempo livre", "Se sobrar tempo à noite, pesque no lago da montanha. A referência é ter 50 peixes no tanque no fim do outono.", 30, "Outono 1");
        b.Edit("751", "Estimativa final de 500 mil G", "O autor estima um saldo em torno de 500 mil G. O saldo não é um requisito para concluir as tarefas.",
            "Balanço do outono", note: true);
        // O conselho 758 pertence ao epílogo, fora da agenda. A data real da partida pode ser posterior.
        b.Ending = "O Ultimate vai até 30 do outono do ano 1. O autor estima 500 mil G, sem exigir esse saldo. Para o inverno, sugere máquinas de maionese, queijo e novelos, pesca lendária e receitas. São ideias para depois do desafio.";
    }
}
