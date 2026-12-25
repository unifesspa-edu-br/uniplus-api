namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Globalization;

using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As pessoas fictícias da medição com cotas: tudo o que cada uma tem sai da posição dela na lista de inscrições. O curso é o
/// resto da posição pelos 40 cursos, e a turma, o quociente: cada turma tem uma pessoa em cada curso.
/// </summary>
internal static class InscritosComCotasDeTeste
{
    internal const int Cursos = 40;

    internal static readonly string[] Edicoes = [ProcessoDoEnemPublicadoDeTeste.Edicao, "2026"];

    private static readonly int[] PassosDasAreas = [7, 11, 13, 17];

    private static readonly string[] PretaPardaOuIndigenaDeBaixaRenda = ["AC", "LI_EP", "LB_EP", "LI_PPI", "LB_PPI"];

    // De cada dez pessoas, uma concorre só na ampla, nove optam pelas cotas, sete têm baixa renda, cinco são pretas, pardas ou
    // indígenas, uma é quilombola e uma tem deficiência: em média, quatro modalidades por pessoa.
    private static readonly string[][] ModalidadesPorPerfil =
    [
        ["AC"],
        ["AC", "LI_EP"],
        ["AC", "LI_EP", "LI_PPI"],
        ["AC", "LI_EP", "LB_EP"],
        PretaPardaOuIndigenaDeBaixaRenda,
        PretaPardaOuIndigenaDeBaixaRenda,
        PretaPardaOuIndigenaDeBaixaRenda,
        PretaPardaOuIndigenaDeBaixaRenda,
        ["AC", "LI_EP", "LB_EP", "LI_Q", "LB_Q"],
        ["AC", "AC_PCD", "LI_EP", "LB_EP", "LI_PCD", "LB_PCD"],
    ];

    internal static string[] Modalidades(int ordem) => ModalidadesPorPerfil[ordem / Cursos % ModalidadesPorPerfil.Length];

    /// <summary>Uma data para cada pessoa, até 20 mil: o desempate por idade separa todas as que têm as mesmas notas.</summary>
    internal static DateOnly Nascimento(int ordem) => new DateOnly(1950, 1, 1).AddDays(ordem % 20_000);

    /// <summary>A linha do retorno do INEP da pessoa na edição, com as notas diferentes de uma edição para a outra.</summary>
    internal static string LinhaDoRetorno(string cpf, int ordem, string edicao)
    {
        int turma = TurmaDasNotas(ordem / Cursos);
        bool primeiraEdicao = string.Equals(edicao, Edicoes[0], StringComparison.Ordinal);
        int semente = (turma * Cursos) + (ordem % Cursos) + (primeiraEdicao ? 0 : 3_000);
        string[] areas = [.. PassosDasAreas.Select(passo => ((4_000 + (semente * passo % 6_001)) / 10m).ToString("0.0", CultureInfo.InvariantCulture))];
        string redacao = FicaAbaixoDoCorte(turma, primeiraEdicao) ? "380" : (400 + (20 * (semente % 31))).ToString(CultureInfo.InvariantCulture);
        int numero = primeiraEdicao ? ordem : ordem + 1_000_000;
        return ArquivoDoInepSintetico.Linha(PersonasDeTeste.Candidatas[0], numero, [.. areas, redacao], cpf: cpf);
    }

    // Uma turma em cada vinte repete as notas da anterior: uma em cada dez pessoas tem outra, no mesmo curso, com notas iguais.
    private static int TurmaDasNotas(int turma) => turma % 20 == 2 ? turma - 1 : turma;

    // Uma turma em cada onze fica abaixo de 400 na redação nas duas edições, e é eliminada; uma em cada três, só na primeira.
    private static bool FicaAbaixoDoCorte(int turma, bool primeiraEdicao) => turma % 11 == 5 || (primeiraEdicao && turma % 3 == 1);
}
