namespace Unifesspa.UniPlus.Kernel.Domain.DivulgacaoProvisoria;

public sealed record ProcessoDivulgadoProvisoriamente
{
    public required string IdentificadorLegivel { get; init; }
    public required string Nome { get; init; }
    public required string NumeroDoEdital { get; init; }
    public required int AnoDoEdital { get; init; }
    public required DateOnly DataDoEdital { get; init; }
    public required Guid ProcessoSeletivoId { get; init; }
    public required Guid AtoDoEditalId { get; init; }
    public required Guid DocumentoDoEditalId { get; init; }
    public required DateTimeOffset InscricoesDe { get; init; }
    public required DateTimeOffset InscricoesAte { get; init; }
    public required int TotalDeVagas { get; init; }
    public required string TipoProcessoCodigo { get; init; }
    public required string TipoProcessoNome { get; init; }
    public required IReadOnlyList<string> ModalidadesOfertadas { get; init; }
    public required int OpcoesDeCurso { get; init; }
    public required string ChaveDoEditalNoAcervo { get; init; }
    public required string NomeDoArquivoDoEdital { get; init; }
    public required long TamanhoDoEditalEmBytes { get; init; }
    public required string ResumoSha256DoEdital { get; init; }
}
