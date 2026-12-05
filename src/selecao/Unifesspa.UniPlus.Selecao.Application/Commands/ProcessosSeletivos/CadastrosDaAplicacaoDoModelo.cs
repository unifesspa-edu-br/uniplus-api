namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// Os cadastros que a aplicação de um modelo de formulário consulta. Guarda só as portas, e o handler o recebe pronto.
/// </summary>
public sealed class CadastrosDaAplicacaoDoModelo(
    IDadoCandidatoReader dados,
    ITermoConsentimentoReader termos,
    IModalidadeReader modalidades,
    CadastrosDosDocumentosExigidos documentos)
{
    internal IDadoCandidatoReader Dados { get; } = dados;

    internal ITermoConsentimentoReader Termos { get; } = termos;

    internal IModalidadeReader Modalidades { get; } = modalidades;

    internal CadastrosDosDocumentosExigidos Documentos { get; } = documentos;
}
