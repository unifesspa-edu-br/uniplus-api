namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record EvidenciaDoRetornoDoInep
{
    private EvidenciaDoRetornoDoInep(FormaDaEvidenciaDoInep forma, int edicaoDoExame, int? partesRecebidas = null, int? totalDePartes = null) =>
        (Forma, EdicaoDoExame, PartesRecebidas, TotalDePartes) = (forma, edicaoDoExame, partesRecebidas, totalDePartes);

    public FormaDaEvidenciaDoInep Forma { get; }
    public int EdicaoDoExame { get; }
    public int? PartesRecebidas { get; }
    public int? TotalDePartes { get; }

    public static EvidenciaDoRetornoDoInep EdicaoNaoIndicada(int edicaoDoExame) => new(FormaDaEvidenciaDoInep.EdicaoNaoIndicada, edicaoDoExame);
    public static EvidenciaDoRetornoDoInep InscricoesAindaAbertas(int edicaoDoExame) => new(FormaDaEvidenciaDoInep.InscricoesAindaAbertas, edicaoDoExame);
    public static EvidenciaDoRetornoDoInep InscricaoForaDoUltimoEnvio(int edicaoDoExame) => new(FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio, edicaoDoExame);
    public static EvidenciaDoRetornoDoInep ConsultaIncompleta(int edicaoDoExame, int partesRecebidas, int totalDePartes) => new(FormaDaEvidenciaDoInep.ConsultaIncompleta, edicaoDoExame, partesRecebidas, totalDePartes);
    public static EvidenciaDoRetornoDoInep ConsultaAindaNaoGerada(int edicaoDoExame) => new(FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada, edicaoDoExame);
    public static EvidenciaDoRetornoDoInep ConflitoPendente(int edicaoDoExame) => new(FormaDaEvidenciaDoInep.ConflitoPendente, edicaoDoExame);
    public static EvidenciaDoRetornoDoInep ComResultado(int edicaoDoExame) => new(FormaDaEvidenciaDoInep.ComResultado, edicaoDoExame);
    public static EvidenciaDoRetornoDoInep SemResultado(int edicaoDoExame) => new(FormaDaEvidenciaDoInep.SemResultado, edicaoDoExame);
}
