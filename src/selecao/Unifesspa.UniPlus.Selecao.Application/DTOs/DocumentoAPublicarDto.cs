namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Domain.Enums;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>
/// Resposta do passo 1 (iniciar o envio). <paramref name="ContentTypeExigido"/> é o valor exato do
/// header <c>Content-Type</c> que o PUT direto ao <see cref="UrlUpload"/> precisa enviar — a
/// assinatura SigV4 da URL o inclui como header assinado, então qualquer variação (ex.:
/// <c>application/pdf; charset=utf-8</c>) faz o armazenamento rejeitar com SignatureDoesNotMatch
/// antes de chegar à validação de negócio.
/// </summary>
public sealed record IniciarEnvioDoDocumentoAPublicarDto(
    Guid DocumentoAPublicarId,
    Uri UrlUpload,
    string ContentTypeExigido,
    DateTimeOffset ExpiraEm);

/// <summary>
/// Documento a publicar como o cliente administrativo o enxerga — resposta do
/// passo 3 (confirmar o envio) e item da leitura dos documentos de um Processo
/// Seletivo. Um só tipo para os dois estados do ciclo de vida: o pendente
/// existe de verdade no contrato, porque é ele que deixa a retomada de um
/// rascunho distinguir "o upload nunca foi confirmado" de "não há documento".
/// <para>
/// Nada aqui endereça o storage. <c>ObjectKey</c>, <c>ObjectKeyConfirmado</c> e
/// as URLs pre-assinadas ficam de fora por decisão de contrato, não por
/// esquecimento: a URL de PUT ainda vale até o TTL expirar, e quem a conhece
/// pode sobrescrever o objeto que o documento pendente aponta.
/// </para>
/// </summary>
public sealed record DocumentoAPublicarDto
{
    public required Guid Id { get; init; }
    public required Guid ProcessoSeletivoId { get; init; }
    public required CodigoComRotulo<FinalidadeDoDocumento> Finalidade { get; init; }

    /// <summary>A fase para cujos atos o arquivo foi enviado; nula quando quem o enviou foi a unidade dona do processo.</summary>
    public required Guid? FaseId { get; init; }

    public required string NomeArquivo { get; init; }
    public required string TipoDeMidia { get; init; }
    public required CodigoComRotulo<StatusArquivoEnviado> Status { get; init; }
    public required DateTimeOffset CriadoEm { get; init; }
    public required DateTimeOffset ExpiraEm { get; init; }
    public required long? TamanhoBytes { get; init; }
    public required string? HashSha256 { get; init; }
    public required DateTimeOffset? ConfirmadoEm { get; init; }
    public string? MotivoDaRecusa { get; init; }
    public string? Mensagem { get; init; }
}
