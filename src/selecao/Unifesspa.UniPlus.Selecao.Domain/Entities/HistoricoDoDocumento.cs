namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed record HistoricoDoDocumento
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid InscricaoId { get; init; }
    public Guid PreenchimentoId { get; init; }
    public Guid? OcorrenciaId { get; init; }
    public string? GrupoCodigo { get; init; }
    public string? MembroId { get; init; }
    public Guid? RecursoId { get; init; }
    public string FaseChave { get; init; } = null!;
    public AutoriaDoHistorico Autoria { get; init; }
    public string? Conta { get; init; }
    public DateTimeOffset RegistradoEm { get; init; }
    public Guid DocumentoId { get; init; }
    public Guid ArquivoId { get; init; }
    public Guid ExigenciaId { get; init; }
    public string TipoDocumentoCodigo { get; init; } = null!;
    public string NomeDoDocumento { get; init; } = null!;
    public FormatoPermitido Formato { get; init; }
    public long TamanhoBytes { get; init; }
    public string? HashSha256 { get; init; }
    public OperacaoDoHistoricoDoDocumento Operacao { get; init; }

    public void Conferir()
    {
        if (!Enum.IsDefined(Autoria) || (Autoria != AutoriaDoHistorico.Sistema && string.IsNullOrWhiteSpace(Conta)) || Conta?.Length > 255)
        {
            throw new InvalidOperationException("A autoria e a conta do histórico são inválidas.");
        }
        if (!Enum.IsDefined(Operacao))
        {
            throw new InvalidOperationException("A operação do histórico é inválida.");
        }
    }
}
