using System.Buffers.Binary;
using System.Globalization;

namespace Refarmed.Tools;

/// <summary>Identidade estável no jogo, nome de exibição e termos alternativos da pesquisa.</summary>
public sealed record Villager(short Id, string Name, string Aliases)
{
    /// <summary>Mostra o nome principal na seleção sem misturar os apelidos usados pela
    /// busca.</summary>
    public override string ToString() => Name;
}

/// <summary>Catálogo e rotinas de referência para os cartões de localização dos moradores.</summary>
public static class VillagerOverlay
{
    /// <summary>Início dos registros de moradores, anterior aos campos de amizade no
    /// catálogo.</summary>
    public const int Address = 0x76220;
    /// <summary>Distância em bytes entre registros, incluindo o itinerário diário de cada
    /// ator.</summary>
    public const int ActorSize = 468;
    /// <summary>Número de registros físicos, incluindo os que não aparecem na lista de
    /// acompanhamento.</summary>
    public const int ActorCount = 37;
    /// <summary>Moradores selecionáveis. Use o ID de cada registro para localizar o ator, pois a
    /// lista omite alguns índices.</summary>
    public static IReadOnlyList<Villager> People { get; } =
    [
        new(1, "Jeff", ""), new(2, "Sasha", ""), new(3, "Karen", ""), new(4, "Saibara", "Ferreiro"),
        new(5, "Gray", ""), new(6, "Doug", ""), new(7, "Ann", "Ran"), new(8, "Doutor", "Doctor Tim Médico"),
        new(9, "Elli", "Ellie"), new(10, "Carter", "Pastor"), new(11, "Cliff", ""), new(12, "Basil", ""),
        new(13, "Anna", ""), new(14, "Mary", "Marie"), new(15, "Barley", ""), new(16, "May", ""),
        new(17, "Thomas", "Prefeito"), new(18, "Lillia", "Lilia"), new(19, "Rick", ""), new(20, "Popuri", ""),
        new(21, "Duke", ""), new(22, "Manna", "Mana"), new(23, "Ellen", ""), new(24, "Gotz", "Götz"),
        new(25, "Kai", ""), new(26, "Zack", ""), new(28, "Harris", "Policial"), new(29, "Kano", ""),
        new(31, "Louis", ""), new(32, "Greg", "Pescador"), new(34, "Stu", ""), new(35, "Won", "Huang")
    ];

    /// <summary>Filtra os personagens pelo nome ou pelos termos alternativos cadastrados.</summary>
    public static IEnumerable<Villager> Search(string name)
    {
        string query = name.Trim();
        var compare = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
        return People.Where(person => compare.IndexOf($"{person.Name} {person.Aliases}", query,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
            .OrderBy(person => person.Name, StringComparer.CurrentCultureIgnoreCase);
    }

    /// <summary>Exige correspondência entre o registro do personagem e a área atual para confirmar
    /// presença.</summary>
    public static bool Present(ReadOnlySpan<byte> actor, short id, uint area)
    {
        if (actor.Length != ActorSize || id <= 0 || area == 0 ||
            BinaryPrimitives.ReadInt16LittleEndian(actor) != id ||
            BinaryPrimitives.ReadUInt32LittleEndian(actor[44..]) != area)
            return false;
        // A área atribuída não basta. O bit 0x1000 seleciona qual indicador de presença conferir no
        // ator.
        ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(actor[30..]);
        return (flags & ((flags & 0x1000) != 0 ? 0x0800 : 0x0100)) != 0;
    }

    /// <summary>Datas em que a previsão de rotina deve ser suspensa. A estação começa em zero e o
    /// dia em um.</summary>
    public static bool Festival(int season, int day) => season switch
    {
        0 => day is 1 or 8 or 14 or 18 or 22,
        1 => day is 1 or 7 or 12 or 20 or 24,
        2 => day is 3 or 9 or 13 or 21,
        3 => day is 10 or 14 or 24 or 30,
        _ => false
    };

    /// <summary>Período de permanência em um local, em minutos, com início inclusivo e fim
    /// exclusivo.</summary>
    private sealed record Slot(int Start, int End, string Place);
    /// <summary>Agrupa os intervalos de uma mesma regra de dia e clima. Lacunas entre horários ficam
    /// sem previsão.</summary>
    private sealed record Routine(string Day, Slot[] Slots);
    private static readonly Dictionary<short, Routine[]> Routines = Parse();

    /// <summary>Estima o destino pela primeira rotina compatível. Faixas sem cobertura ficam sem
    /// previsão.</summary>
    public static string? Track(short id, int weekday, int minute, int season, int weather, bool festival)
    {
        if (festival || weather is < 0 or > 2 || weekday is < 0 or > 6 || minute is < 0 or > 1439 ||
            id == 25 && season != 1 || !Routines.TryGetValue(id, out var schedules))
            return null;
        // Estenda a madrugada até as 06h do dia de trabalho seguinte para manter os intervalos em
        // ordem.
        if (minute < 360)
            minute += 1440;
        foreach (var schedule in schedules)
        {
            string rule = schedule.Day;
            if (rule == "*" || rule == "r" && weather == 1 || rule.Length > 1 && rule[0] == 'r' &&
                weather == 1 && rule[1..].Contains((char)('0' + weekday)) || rule[0] != 'r' &&
                rule.Contains((char)('0' + weekday)))
                return schedule.Slots.FirstOrDefault(slot => minute >= slot.Start && minute < slot.End)?.Place;
        }
        return null;
    }

    /// <summary>Expande a agenda textual em intervalos de minutos, preservando a prioridade declarada para os
    /// dias especiais.</summary>
    private static Dictionary<short, Routine[]> Parse() => Agenda.Split('\n', StringSplitOptions.TrimEntries |
        StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('|')).GroupBy(row => short.Parse(row[0]))
        .ToDictionary(group => group.Key, group => group.Select(row => new Routine(row[1],
            row[2].Split(';', StringSplitOptions.RemoveEmptyEntries).Select(block =>
            {
                string[] parts = block.Split('=', 2);
                string[] range = parts[0].Split('-', 2);
                return new Slot(ParseTime(range[0]), ParseTime(range[1]), parts[1]);
            }).ToArray())).ToArray());

    /// <summary>Converte HHmm em minutos. O fim aberto corresponde às 06h do dia seguinte, ou 1.800
    /// minutos.</summary>
    private static int ParseTime(string value) => value == "*" ? 1800 :
        int.Parse(value[..2], CultureInfo.InvariantCulture) * 60 + int.Parse(value[2..], CultureInfo.InvariantCulture);

    // Fontes dos intervalos: harvestmoonbtn.com.br/aldeoes e /garotas.
    // Formato de cada linha: ID | regra | intervalos HHmm-HHmm=local separados por ponto e vírgula.
    // A regra usa os dias 0 a 6, prefixo r para chuva e * como padrão. No fim do horário, * vale 06h do dia seguinte.
    // A primeira regra aplicável prevalece até nas lacunas. Não complete esses horários com uma regra posterior.
    private const string Agenda = """
1|2|0600-1000=Supermercado;1050-1300=Igreja;1345-1610=Clínica;1630-*=Supermercado
1|0|0600-1310=Supermercado;1400-1600=Hospedaria;1650-*=Supermercado
1|*|0600-*=Supermercado
2|r|0600-*=Supermercado
2|2|0600-0700=Supermercado;0800-1000=Rancho Yodel;1050-1300=Granja;1350-1600=Casa de Ellen;1640-*=Supermercado
2|*|0600-1300=Supermercado;1330-1600=Praça;1645-*=Supermercado
3|r2|0600-1300=Supermercado · residência;1400-1600=Casa de Gotz;1700-1900=Supermercado · residência;1930-2200=Hospedaria;2230-*=Supermercado · residência
3|0|0600-1900=Supermercado · residência;1930-2200=Hospedaria;2230-*=Supermercado · residência
3|r|0600-0800=Supermercado · residência;0800-1000=Supermercado · loja;1000-1300=Supermercado · residência;1300-1600=Supermercado · loja;1600-*=Supermercado · residência
3|2|0600-0800=Supermercado · residência;0800-1030=Fora do supermercado;1030-1300=Supermercado · loja;1400-1600=Fontes termais;1700-1900=Supermercado · residência;1930-2200=Hospedaria;2230-*=Supermercado · residência
3|*|0600-0800=Supermercado · residência;0800-1030=Fora do supermercado;1030-1300=Supermercado · residência;1300-1600=Supermercado · loja;1600-1900=Supermercado · residência;1930-2200=Praia;2250-*=Supermercado · residência
4|r|0600-*=Ferraria
4|4|0600-0700=Ferraria;0800-1000=Pico da montanha;1030-1300=Ferraria;1350-1600=Supermercado;1655-*=Ferraria
4|*|0600-*=Ferraria
5|r4|0600-1000=Hospedaria;1040-1300=Ferraria;1340-1600=Biblioteca;1650-*=Hospedaria
5|4|0600-0700=Hospedaria;0800-1000=Pico da montanha;1030-1300=Ferraria;1330-1600=Biblioteca;1650-*=Hospedaria
5|*|0600-0700=Hospedaria;0750-1300=Ferraria;1340-1600=Biblioteca;1650-*=Hospedaria
6|*|0600-*=Hospedaria
7|r|0600-0700=Hospedaria;0730-1000=Fundos da hospedaria;1000-1300=Hospedaria · andar de cima;1300-1600=Hospedaria · térreo;1600-1900=Hospedaria · andar de cima;1900-*=Hospedaria · térreo
7|*|0600-0700=Hospedaria;0730-1000=Fontes termais;1030-1300=Hospedaria · andar de cima;1300-1600=Hospedaria · térreo;1600-1900=Hospedaria · andar de cima;1900-*=Hospedaria · térreo
8|r3|0600-0700=Clínica;0750-1000=Igreja;1040-1310=Clínica;1400-1600=Biblioteca;1650-*=Clínica
8|3|0600-0700=Clínica;0800-1000=Lago da montanha;1040-1310=Clínica;1400-1600=Biblioteca;1650-*=Clínica
8|*|0600-*=Clínica
9|3|0600-0900=Clínica;0945-1300=Casa de Ellen;1340-1600=Supermercado;1645-1910=Casa de Ellen;1945-*=Clínica
9|*|0600-*=Clínica
10|*|0600-0900=Fora da igreja;0900-1300=Igreja;1600-*=Igreja
11|*|0600-0900=Hospedaria
12|1|0600-0700=Casa de Basil;0830-1000=Campo de flores;1130-1900=Casa de Basil;1930-2200=Hospedaria;2230-*=Casa de Basil
12|*|0600-1900=Casa de Basil;1930-2200=Hospedaria;2230-*=Casa de Basil
13|r1|0600-1300=Casa de Anna;1330-1600=Supermercado;1630-*=Casa de Anna
13|r|0600-*=Casa de Anna
13|1|0600-0700=Casa de Anna;0830-1000=Campo de flores;1130-1300=Casa de Anna;1330-1600=Supermercado;1630-*=Casa de Anna
13|*|0600-1300=Casa de Anna;1400-1600=Praça;1700-*=Casa de Anna
14|r1|0600-1300=Casa de Basil;1340-1600=Supermercado;1650-*=Casa de Basil
14|1|0600-0700=Casa de Basil;0800-1000=Montanha;1100-1300=Casa de Basil;1340-1600=Supermercado;1650-*=Casa de Basil
14|*|0600-1000=Casa de Basil;1000-1600=Biblioteca;1600-*=Casa de Basil
15|r1|0600-0800=Fora do rancho;0900-1300=Casa do prefeito;1340-*=Rancho Yodel
15|1|0600-0800=Fora do rancho;0850-1300=Casa do prefeito;1340-1610=Fontes termais;1650-*=Rancho Yodel
15|*|0600-0800=Fora do rancho;0800-*=Rancho Yodel
16|r|0600-*=Rancho Yodel
16|1|0600-0700=Rancho Yodel;0700-1100=Fora do rancho;1100-1300=Rancho Yodel;1340-1600=Fontes termais;1640-*=Rancho Yodel
16|*|0600-0700=Rancho Yodel;0700-1100=Fora do rancho;1100-1300=Rancho Yodel;1600-*=Rancho Yodel
17|r6|0600-0700=Casa do prefeito;0740-1000=Supermercado;1040-1300=Casa de Ellen;1310-*=Casa do prefeito
17|r0|0600-1000=Casa do prefeito;1010-1300=Casa de Ellen;1310-*=Casa do prefeito
17|6|0600-0700=Casa do prefeito;0740-1000=Supermercado;1040-1300=Casa de Ellen;1330-1600=Praça;1650-*=Casa do prefeito
17|0|0600-1000=Casa do prefeito;1010-1300=Casa de Ellen;1330-1600=Praça;1650-*=Casa do prefeito
17|*|0600-*=Casa do prefeito
18|0|0600-1300=Granja;1330-1600=Clínica;1650-*=Granja
18|*|0600-*=Granja
19|r2|0600-1300=Granja;1340-1600=Ferraria;1640-*=Granja
19|r|0600-0700=Fora da granja;0700-1300=Granja;1300-1600=Fora da granja;1600-*=Granja
19|2|0600-0700=Fora da granja;0740-1000=Praça;1050-1300=Granja;1340-1600=Ferraria;1640-*=Granja
19|*|0600-0700=Fora da granja;0730-1000=Fora do supermercado;1030-1300=Granja;1300-1600=Fora da granja;1600-*=Granja
20|r0|0600-0900=Granja;0930-1300=Igreja;1330-*=Granja
20|r|0600-*=Granja
20|0|0600-0900=Granja;0930-1300=Igreja;1330-1730=Praça;1800-*=Granja
20|*|0600-0700=Granja;0745-1000=Fontes termais;1045-*=Granja
21|6|0600-1310=Vinícola;1350-1600=Hospedaria;1640-*=Vinícola
21|*|0600-1000=Vinícola;1040-1300=Armazém da vinícola;1400-1700=Fora da vinícola;1710-1900=Vinícola;2000-2200=Hospedaria;2310-*=Vinícola
22|6|0600-1000=Vinícola;1040-1300=Casa de Anna;1340-1600=Praça;1650-*=Vinícola
22|*|0600-1300=Vinícola;1340-1600=Praça;1650-*=Vinícola
23|*|0600-*=Casa de Ellen
24|6|0600-0700=Casa de Gotz;0800-1010=Campo de flores;1040-1300=Casa do prefeito;1340-1600=Supermercado;1640-*=Casa de Gotz
24|0|0600-1300=Casa de Gotz;1340-1610=Pico da montanha;1640-*=Casa de Gotz
24|*|0600-0700=Casa de Gotz;0800-1000=Lago da montanha;1040-1300=Casa de Gotz;1330-1600=Bosque do lenhador;1640-*=Casa de Gotz
25|*|0600-0800=Loja da praia;0800-1130=Fora da loja da praia;1130-1300=Loja da praia;1300-1700=Fora da loja da praia;1700-*=Loja da praia
26|*|0600-0700=Casa de Zack;0740-1000=Supermercado;1040-1600=Casa de Zack;1650-1750=Fazenda;1950-*=Casa de Zack
28|*|0600-0700=Casa do prefeito;0830-0900=Rancho Yodel;1000-1300=Casa de Gotz;1400-1600=Hospedaria;1630-1900=Casa do prefeito;1900-2200=Fora da casa do prefeito;2200-*=Casa do prefeito
29|*|0600-1900=Casa do prefeito;1940-2210=Hospedaria;2240-*=Casa do prefeito
31|6|0600-0700=Casa de Gotz;0800-1000=Campo de flores;1040-*=Casa de Gotz
31|*|0600-*=Casa de Gotz
32|560|0600-0700=Casa de Zack;0700-1000=Píer;1000-1900=Casa de Zack;1900-2200=Píer;2200-*=Casa de Zack
32|*|0600-*=Casa de Zack
34|r|0600-*=Casa de Ellen
34|*|0600-1300=Casa de Ellen;1310-1600=Fora da casa de Ellen;1615-*=Casa de Ellen
35|*|1300-1600=Hospedaria
""";
}
