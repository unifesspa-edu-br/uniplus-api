namespace Unifesspa.UniPlus.Kernel.Domain.DivulgacaoProvisoria;

public static class ProcessosDivulgadosProvisoriamente
{
    public const string TipoDoAtoCodigo = "EDITAL_ABERTURA";
    public const string TipoDoAtoNome = "Edital";
    private const long TamanhoDoEdital50 = 950697;
    private const long TamanhoDoEdital51 = 890299;
    private const string ResumoDoEdital50 = "c90f5827a437e571218c46a950ded55a85ee450e23e7b1b5970e59ea387b8d83";
    private const string ResumoDoEdital51 = "9254b2df98b6a7a61d2d1a3f09c76ec2616fc88977efac2b33ad786c78f1033e";
    private static readonly IReadOnlyList<string> Modalidades = Array.AsReadOnly<string>(
        ["AC", "LB_PPI", "LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP", "AC_PCD"]);

    public static IReadOnlyList<ProcessoDivulgadoProvisoriamente> Todos { get; } = Array.AsReadOnly<ProcessoDivulgadoProvisoriamente>(
    [
        new()
        {
            IdentificadorLegivel = "psr-2027-edital-50",
            Nome = "Processo Seletivo Regular - PSR/2027",
            NumeroDoEdital = "50/2026",
            AnoDoEdital = 2026,
            DataDoEdital = new DateOnly(2026, 12, 4),
            ProcessoSeletivoId = Guid.Parse("50000000-2026-4000-8000-000000000001"),
            AtoDoEditalId = Guid.Parse("50000000-2026-4000-8000-000000000002"),
            DocumentoDoEditalId = Guid.Parse("50000000-2026-4000-8000-000000000003"),
            InscricoesDe = new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.FromHours(-3)),
            InscricoesAte = new DateTimeOffset(2027, 1, 11, 23, 59, 0, TimeSpan.FromHours(-3)),
            TotalDeVagas = 1330,
            TipoProcessoCodigo = "REGULAR_UNIFICADO",
            TipoProcessoNome = "Processo Seletivo Regular Unificado",
            ModalidadesOfertadas = Modalidades,
            OpcoesDeCurso = 2,
            ChaveDoEditalNoAcervo = "editais/2026/ceps/edital/psr-2027/edital-50-2026.pdf",
            NomeDoArquivoDoEdital = "edital-50-2026.pdf",
            TamanhoDoEditalEmBytes = TamanhoDoEdital50,
            ResumoSha256DoEdital = ResumoDoEdital50,
        },
        new()
        {
            IdentificadorLegivel = "medicina-2027-edital-51",
            Nome = "Processo Seletivo Regular para o curso de Medicina 2027",
            NumeroDoEdital = "51/2026",
            AnoDoEdital = 2026,
            DataDoEdital = new DateOnly(2026, 12, 4),
            ProcessoSeletivoId = Guid.Parse("51000000-2026-4000-8000-000000000001"),
            AtoDoEditalId = Guid.Parse("51000000-2026-4000-8000-000000000002"),
            DocumentoDoEditalId = Guid.Parse("51000000-2026-4000-8000-000000000003"),
            InscricoesDe = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.FromHours(-3)),
            InscricoesAte = new DateTimeOffset(2027, 1, 16, 23, 59, 0, TimeSpan.FromHours(-3)),
            TotalDeVagas = 30,
            TipoProcessoCodigo = "REGULAR_UNIFICADO",
            TipoProcessoNome = "Processo Seletivo Regular Unificado",
            ModalidadesOfertadas = Modalidades,
            OpcoesDeCurso = 1,
            ChaveDoEditalNoAcervo = "editais/2026/ceps/edital/psr-medicina-2027/edital-51-2026.pdf",
            NomeDoArquivoDoEdital = "edital-51-2026.pdf",
            TamanhoDoEditalEmBytes = TamanhoDoEdital51,
            ResumoSha256DoEdital = ResumoDoEdital51,
        },
    ]);

    public static ProcessoDivulgadoProvisoriamente? PorIdentificador(string? identificador) =>
        Todos.FirstOrDefault(p => p.IdentificadorLegivel == identificador);

    public static ProcessoDivulgadoProvisoriamente? PorProcessoSeletivoId(Guid id) =>
        Todos.FirstOrDefault(p => p.ProcessoSeletivoId == id);
}
