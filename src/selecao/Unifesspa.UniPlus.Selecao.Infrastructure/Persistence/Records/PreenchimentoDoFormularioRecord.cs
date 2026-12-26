namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class PreenchimentoDoFormularioRecord
{
    public Guid Id { get; set; }
    public Guid InscricaoId { get; set; }
    public string? FormularioCodigo { get; set; }
    public string FaseChave { get; set; } = null!;
    public Guid VersaoConfiguracaoId { get; set; }
    public MotivoDoPreenchimento Motivo { get; set; }
    public Guid? RecursoId { get; set; }
    public Guid? PrazoDeRecursoId { get; set; }
    public Guid? PedidoId { get; set; }
    public Guid? ConvocacaoId { get; set; }
    public string? ModalidadeCodigo { get; set; }
    public string? ModalidadeNome { get; set; }
    public SituacaoDoPreenchimento Situacao { get; set; }
    public DateTimeOffset? EnviadoEm { get; set; }
    public string? EnviadoPor { get; set; }
    public DateTimeOffset? PrazoEncerradoNoFim { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
