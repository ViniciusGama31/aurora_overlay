using System.IO;

namespace Refarmed.Tools.Cheats;

// A ficha de cada presente usa o mesmo identificador que o inventário, inclusive para produtos com nomes
// semelhantes.
internal static partial class JourneyBook
{
    internal const string GiftSource = "https://github.com/coalslav/hmbtn-decomp/blob/a2dd23e4/src/overlay/11_GF_FARM/picture_cells.c#L385";
    internal const string FoodSource = Site + "receitas";
    internal const string ItemSource = Site + "itens";

    // Fatos por ID real do catálogo Aurora, em ordem crescente. Fonte SLUS-01115:
    // farm_tables.c (picture), picture_codes.c e item_villager_reaction. A reação
    // de um item não comprova acesso, entrega nem ganho efetivo de pontos.
    // As variantes de leite, peixes, ovos e produtos G conservam IDs distintos.
    // Ao inserir uma coluna, atualize a mesma posição em todas as linhas de BuildPreferences.
    private static readonly int[] GiftIds =
    [
        0x3A, 0x3E, 0x3F, 0x41, 0x42, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49,
        0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56,
        0x57, 0x58, 0x59, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F, 0x60, 0x61, 0x62,
        0x7A, 0x7B, 0x7C, 0x87, 0x88, 0x89, 0x8A, 0x8B, 0x8C, 0x8D, 0x8E, 0x8F,
        0x90, 0x91, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0x9B,
        0x9C, 0x9D, 0x9E, 0x9F, 0xA0, 0xA1, 0xA2, 0xA3, 0xA5, 0xA6, 0xA7, 0xAD,
        0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9,
        0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5,
        0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xCB, 0xCC, 0xCD, 0xCE, 0xCF, 0xD0, 0xD1,
        0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA, 0xDB, 0xDC, 0xDD,
        0xDE, 0xDF, 0xE0, 0xE1, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xF3, 0xF4,
        0xF5, 0xF7, 0xF8, 0xF9, 0xFB, 0xFC, 0x122, 0x123, 0x124, 0x125
    ];

    // Reutilize as opções do primeiro espaço de itens para que o guia e a mochila exibam o mesmo nome.
    private static readonly Dictionary<int, string> ItemNames = Catalog.LiveFields
        .Single(f => f.Address == 0x71A8A && f.Rule == LiveRule.None).Choices!
        .ToDictionary(choice => (int)choice.Value, choice => choice.Label);

    // Mantenha a inicialização depois de GiftIds e ItemNames. BuildPreferences consulta as duas tabelas.
    private static readonly Dictionary<string, IReadOnlyList<JourneyGift>> Preferences = BuildPreferences();

    /// <summary>Obtém o nome pelo código de produto compartilhado com o editor.</summary>
    internal static string ItemName(int id) => ItemNames.GetValueOrDefault(id) ?? "Item desconhecido";

    /// <summary>Seleciona as reações de um destinatário para montar a ficha de preferências.</summary>
    internal static IReadOnlyList<JourneyGift> Gifts(string name) =>
        Preferences.GetValueOrDefault(name) ?? Array.Empty<JourneyGift>();

    /// <summary>
    /// Valida a quantidade e a escala de reações antes de associar cada coluna ao ID da sua variante.
    /// </summary>
    private static Dictionary<string, IReadOnlyList<JourneyGift>> BuildPreferences()
    {
        // A posição corresponde ao ID em GiftIds. 0 ama, 1 gosta, 2 neutro,
        // 3 não gosta, 4 odeia. Só constam itens selecionáveis no inventário.
        var reactions = new Dictionary<string, string>
        {
            ["Jeff"] = "4442222212222222212122211012411123333331111111222222222112200003111122211111110001121220221221111112220010011222212121111011121221100111102221",
            ["Sasha"] = "4442221212211212121111111222412223133332222111333111111122222222122211122212221112222112221222222222222121233112332222222022132112000000213332",
            ["Karen"] = "4442112221212121111111113222403333343331111222111222222332233330322222222112212222101332041431122214144222322332020222222444211221444222231112",
            ["Saibara"] = "4111213222213222123333331021403331111112222111333333333221333331302233322203322223030332331321132223223010222233213122121333132332333111222222",
            ["Gray"] = "4114122222222222232222222322422420000003111222111222222222110101211122200222022222323223123203122222122222222221221221222202211221022000221111",
            ["Doug"] = "4442222122121212223333311010401303333332111111111333333012210100200000022222222222121122221221222202022111211222111222221222111331021333211110",
            ["Ann"] = "4332221212221222222222221212423434424440222111111222222211133332113322200010001110111101101101101220020000201111101011001100112221010111211111",
            ["Doutor"] = "3331111111111111112200222022020022332220222111222222222122222220201111122220210002232221331322222212212111221122222222222223122221333333211111",
            ["Elli"] = "4442221222332222230000002222421222222222222111222222222222222223111122223122212121222122112121332121211222121222112222222111122222111000112222",
            ["Carter"] = "4201111111111111112222201212423334444441111111111444111112033330200000021210222222202202022202222002222222221222221222222222111141322111221110",
            ["Cliff"] = "4432211211221212222222221212423333333330222111111333333211133331122233301000011010111111110110000031031000300111110020010211112332121222312222",
            ["Basil"] = "4142122221221211121111111100000204444440222222222333333111122221133322212112210001222120101011222120110000131211331111111011222332212222012222",
            ["Anna"] = "4442221222221222220000001212421111111113111111333111111113211111211111133332322222333002313133332110300333033111333333333000131112200000131111",
            ["Mary"] = "4442222222212222111111111010000002222222111111111111111112200002122222233222321012333110203121221131011000012101222222222111111111222111002222",
            ["Barley"] = "4411212212213111121111112121412421131110333111333111111120222223122222222212322122131221331321112113323111211222113212222333133111333222111111",
            ["May"] = "4402222312221222230000001323433424444443111111111111000012244444002222222120120311313001102022121121201222222022332222222000111011000000011110",
            ["Thomas"] = "4431121222211221222222212022203333333331222111111222222122222220222222222212222222121332221321112122221020221322022122111221112221221000221111",
            ["Lillia"] = "4442221211222211231100111202400403333332222111111111222113200003102222222222221222222111222112222121111221122123221222222121112211101000003333",
            ["Rick"] = "4432222221231223222211222221424444444440111222111333333022200000101222222122021212212102012332000321122222222212222221212211211331020111111110",
            ["Popuri"] = "4443221211231322232011011222414444424440111111333222111012144444122221212221210330312003113122000022300121121222223222211200131121020000101110",
            ["Duke"] = "4442212222221122122222221212413334444440222222111222222211033330002232311001111331110331130320111222031011200333000222220121212221111111131111",
            ["Manna"] = "4411111112111111111022101112414444444442111111111222111012211112400122222222321012222020212122222212202210201202122222222111111121211000001111",
            ["Ellen"] = "4441211112212211120000001000403423333330222111333111000011100224101120222210320011131110322111113121320000122111222213233311132011232000001111",
            ["Gotz"] = "4401112221112211212222221222422421111112111111111111333011100000101200000210011112222121201021212102111222200111110111101211111311212333201110",
            ["Kai"] = "4443222211111223222222221313434444443333111111111333333112000000201100132233112222323321122332212203333333311322110333311222111331222444121110",
            ["Zack"] = "4432211212221222222022221112413333033332111222111222333211200000201133300222012221212121221122121222222000200112210020002222211321222000211111",
            ["Harris"] = "4332122121321211211111111122423433333330111222111111331111210000222022220111311000202211212122212111020121212111322223221120211311210000201111",
            ["Kano"] = "4442331321321221221111111000000001111110111222111111113012233330002222223222322222222221312122223201212121022222122222222222211111222111002222",
            ["Louis"] = "4332211212221122222222221211322324444441222222222222222011022221033333322222221112020020221222222122200202022212221122121121222222212111222222",
            ["Greg"] = "4442222221222222122222221222424442222222222222111222222211244441401344421211222121212221112222222142121222211222111222222222212222222222122222",
            ["Stu"] = "4143331322331333331133101203444341111113111111111111000012233334011322212231120320303003013013212010010332133132330221212000111012000222222222",
            ["Won"] = "4432222222222222222222222222422222222222222222222222222222222222211122222222222222222222222222222222222222222222222222222222222222222222222222",
            ["Duendes"] = "4421221222211212121111111202411144444442111111111111000012000100133210322221220102323001203023301001100212033102320333332010111011100000001110",
            ["Bebê"] = "1143331323321313231111111403434344444442111111333444111012233334033344433322321112313221212122212030322333233222323303333300131142131222122222",
        };
        var result = new Dictionary<string, IReadOnlyList<JourneyGift>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, row) in reactions)
        {
            if (row.Length != GiftIds.Length || row.Any(c => c is < '0' or > '4'))
                throw new InvalidDataException($"Preferências incompletas de {name}.");
            // Converta cada dígito na reação correspondente antes de ordenar as fichas para exibição.
            result[name] = GiftIds.Select((id, i) => new JourneyGift(id, ItemNames[id], row[i] - '0', Obtain(id)))
                .OrderBy(gift => gift.Reaction).ThenBy(gift => gift.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        // event_commands.c, reação dos duendes: as sete cores usam a mesma reação.
        foreach (string helper in Catalog.SpriteNames)
            result[helper] = result["Duendes"];
        return result;
    }

    // Uma forma de obter cada item. Para pratos, um conjunto de ingredientes
    // e utensílios, não a lista de todas as variantes possíveis.
    /// <summary>Fornece uma forma conhecida de obter o produto escolhido na enciclopédia.</summary>
    internal static string Obtain(int id) => id switch
    {
        0x3A => "Recolha uma pedra pequena no campo.",
        0x3E => "Recolha um galho no terreno da fazenda.",
        0x3F => "Retire madeira da reserva junto à casa.",
        >= 0x41 and <= 0x43 => "Primavera · compre sementes no supermercado e cultive.",
        // event/milestones.c usa >= GROUP_SHIPMENT_THRESHOLD (101).
        0x44 => "Primavera · venda 101 de cada um dos outros quatro cultivos da primavera e procure as sementes no mercado.",
        0x45 => "Primavera · compre sementes de repolho com Won na hospedaria.",
        >= 0x46 and <= 0x48 => "Verão · compre sementes no supermercado e cultive.",
        0x49 => "Verão · venda 101 de cada um dos outros quatro cultivos de verão e procure as sementes no mercado.",
        0x4A => "Verão · compre sementes de abacaxi com Won na hospedaria.",
        >= 0x4B and <= 0x4D => "Outono · compre sementes no supermercado e cultive.",
        0x4E => "Outono · venda 101 de cada um dos outros quatro cultivos de outono e procure as sementes no mercado.",
        0x4F => "Outono · compre sementes de pimentão com Won na hospedaria.",
        0x51 or 0x55 => "Primavera · procure as flores no campo da montanha.",
        0x52 => "Verão · procure as flores perto da casa de Gotz e na montanha.",
        0x53 => "Outono · procure na montanha ou plante sementes Magic Red.",
        0x54 => "Outono · plante Magic Red de Won. A flor vermelha é a variante rara.",
        0x56 => "Compre sementes de Orange Cup com Won e plante na estufa.",
        0x57 => "Outono · recolha sob a macieira da fazenda.",
        0x58 => "Primavera · recolha perto das fontes termais.",
        0x59 => "Outono · procure as uvas perto do lago da montanha.",
        0x5A => "Outono · procure nas fontes, na casa de Gotz ou na montanha.",
        0x5B => "Outono · procure perto da casa de Gotz. É venenoso.",
        0x5C => "Outono · procure na montanha, depois da ponte.",
        0x5D => "Primavera · procure nas fontes ou perto da casa de Gotz.",
        0x5E => "Verão · procure nas fontes ou perto da casa de Gotz.",
        0x5F => "Outono · procure nas fontes ou perto da casa de Gotz.",
        0x60 => "Use a enxada nos andares profundos da mina da Cachoeira ou explore a mina de Inverno.",
        0x61 or 0x62 => "Inverno · atravesse o lago congelado e cave na mina da ilha.",
        >= 0x7A and <= 0x7C => "Cave na mina da Cachoeira. Confira a disponibilidade no andar pela aba Mineração.",
        0x87 => "Jogue um ovo na fonte termal.",
        >= 0x8B and <= 0x8D => "Ordenhe uma vaca adulta. O tamanho depende da afeição.",
        >= 0x8E and <= 0x90 => "Use leite do tamanho correspondente na máquina de queijo.",
        >= 0x91 and <= 0x93 => "Tosquie uma ovelha com lã. O tamanho depende da afeição.",
        >= 0x94 and <= 0x96 => "Coloque lã do mesmo tamanho na máquina de novelos.",
        0x97 => "Faça flores desabrocharem e recolha o mel da colmeia na macieira.",
        0x98 => "Reserve 500 G para a oferta de maçã especial de Won.",
        0x99 or 0x9A or 0xA5 or 0xA6 or 0xA7 => "Compre no supermercado de Jeff.",
        0x9B or 0x9D => "Compre na clínica.",
        // event/milestones.c usa >= GRASS_SHIPMENT_THRESHOLD (51).
        0x9C => "Venda 51 ervas azuis e confira a versão XL na clínica.",
        0x9E => "Venda 51 ervas verdes e confira a versão XL na clínica.",
        0x9F or 0xA0 => "Compre com Manna no balcão da vinícola.",
        >= 0xA1 and <= 0xA3 => "Pesque com a vara de Greg. Confira o tamanho do peixe.",
        0x88 => "Cozinha · óleo, ovo normal · batedor, vinagre.",
        0x89 => "Cozinha · óleo, ovo bom · batedor, vinagre.",
        0x8A => "Cozinha · óleo, ovo excelente · batedor, vinagre.",
        0xAD => "Cozinha · farinha, ovo, repolho, óleo · faca, frigideira.",
        0xAE => "Cozinha · bolinho de arroz, ovo, óleo · frigideira.",
        0xAF => "Cozinha · óleo, repolho · faca, frigideira, molho de soja.",
        0xB0 => "Cozinha · nabo · panela, missô.",
        0xB1 => "Cozinha · leite, farinha · panela, sal.",
        0xB2 => "Cozinha · curry em pó, bolinho de arroz · panela.",
        0xB3 => "Cozinha · pepino · faca.",
        0xB4 => "Cozinha · morango · liquidificador.",
        0xB5 => "Cozinha · pepino · liquidificador.",
        0xB6 => "Cozinha · morango, abacaxi, maçã, uva silvestre, pepino, repolho, cenoura · liquidificador.",
        0xB7 => "Cozinha · pão, pepino · faca.",
        0xB8 => "Cozinha · nabo · faca, vinagre.",
        0xB9 => "Cozinha · batata, óleo · faca, frigideira.",
        0xBA => "Cozinha · pepino · sal.",
        0xBB => "Cozinha · morango · panela, açúcar.",
        0xBC => "Cozinha · morango, leite · liquidificador.",
        0xBD => "Cozinha · tomate · liquidificador.",
        0xBE => "Cozinha · milho · frigideira.",
        0xBF => "Cozinha · abóbora, leite, ovo · panela, forno, açúcar.",
        0xC0 => "Cozinha · berinjela · frigideira, açúcar, molho de soja, missô.",
        0xC1 => "Cozinha · batata-doce, ovo, manteiga · panela, forno, açúcar.",
        0xC2 => "Cozinha · batata-doce, pedra · forno.",
        0xC3 => "Cozinha · espinafre · panela, molho de soja.",
        0xC4 => "Cozinha · ovo, óleo · frigideira.",
        0xC5 => "Cozinha · ovo, leite, óleo · frigideira.",
        0xC6 => "Cozinha · ovo · panela.",
        0xC7 => "Cozinha · leite · panela.",
        0xC8 => "Cozinha · leite · liquidificador.",
        0xC9 => "Cozinha · queijo, ovo, leite · panela, batedor, forno, açúcar.",
        0xCA => "Cozinha · queijo, pão · panela.",
        0xCB => "Cozinha · maçã · panela, açúcar.",
        0xCC => "Cozinha · maçã, manteiga, ovo, farinha · faca, panela, rolo de massa, forno, açúcar.",
        0xCD => "Cozinha · broto de bambu, bolinho de arroz.",
        0xCE => "Cozinha · cogumelo, bolinho de arroz.",
        0xCF => "Cozinha · trufa, bolinho de arroz.",
        0xD0 => "Cozinha · uva silvestre · panela, açúcar.",
        0xD1 => "Cozinha · bolinho de arroz, sashimi · vinagre.",
        0xD2 => "Cozinha · bolinho de arroz, ovos mexidos, sashimi · faca, vinagre.",
        0xD3 => "Cozinha · pão, geleia de maçã.",
        0xD4 => "Cozinha · pão, uva silvestre.",
        0xD5 => "Cozinha · pão, manteiga.",
        0xD6 => "Cozinha · peixe médio · faca.",
        0xD7 => "Cozinha · peixe médio · frigideira.",
        0xD8 => "Cozinha · farinha, queijo, ketchup · rolo de massa, forno.",
        0xD9 => "O catálogo inclui esta massa, mas a tabela de receitas não indica preparo. Para macarrão, procure Noodles.",
        0xDA => "Cozinha · farinha · faca, panela, rolo de massa.",
        0xDB => "Cozinha · macarrão, curry em pó · panela.",
        0xDC => "Cozinha · farinha, tempurá · faca, panela, rolo de massa.",
        0xDD => "Cozinha · macarrão, óleo · frigideira.",
        0xDE => "Cozinha · farinha, ovo, óleo · frigideira.",
        0xDF => "Cozinha · farinha, manteiga, ovo · rolo de massa, forno, açúcar.",
        0xE0 => "Cozinha · leite, ovo · panela, batedor, açúcar.",
        0xE1 => "Cozinha · farinha, manteiga, ovo · batedor, forno, açúcar.",
        0xE5 => "Cozinha · óleo, ovo de ouro · batedor, vinagre.",
        0xF4 => "Cozinha · farinha, manteiga, ovo, chocolate · rolo de massa, forno, açúcar.",
        0xF5 => "Cozinha · farinha, manteiga, ovo, chocolate · batedor, forno, açúcar.",
        0xFC => "Cozinha · folhas de chá relaxante · panela.",
        0xE3 => "Ordenhe a vaca campeã do festival.",
        0xE4 => "Use leite G na máquina de queijo.",
        0xE6 => "Use lã G na máquina de novelos.",
        0xE7 => "Tosquie a ovelha campeã do festival.",
        0xE8 => "Recolha o ovo da galinha campeã.",
        0xF3 => "No dia 14 do inverno, receba um presente de uma pretendente com afeição adequada.",
        >= 0xF7 and <= 0xF9 => "Leve oricalco e 1.000 G a Saibara. Reserve três dias para o serviço.",
        0xFB => "Na primavera, participe do chá dos duendes levando um presente para cada um.",
        >= 0x122 and <= 0x124 => "Recolha no galinheiro. A qualidade depende da afeição da galinha.",
        // O planejador preserva este ovo e não o inclui na distribuição automática de presentes.
        0x125 => "Ovo único do evento de Popuri. Reserve para incubar enquanto a missão estiver ativa.",
        _ => "Origem ainda não confirmada."
    };
}
