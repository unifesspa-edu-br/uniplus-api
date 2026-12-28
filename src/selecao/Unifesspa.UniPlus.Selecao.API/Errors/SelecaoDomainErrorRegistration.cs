namespace Unifesspa.UniPlus.Selecao.API.Errors;

using System.Diagnostics.CodeAnalysis;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;

[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via IServiceProvider.AddSingleton<IDomainErrorRegistration, SelecaoDomainErrorRegistration>().")]
internal sealed class SelecaoDomainErrorRegistration : IDomainErrorRegistration
{
    // A ordem vale: o registro global guarda o último mapeamento de um código repetido.
    public IEnumerable<KeyValuePair<string, DomainErrorMapping>> GetMappings() => [.. DaConfiguracao(), .. DaPublicacaoEmDiante()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConfiguracao() =>
    [
        .. ErrosDoProcessoSeletivo.Mapeamentos(),
        .. ErrosDaObrigatoriedadeLegal.Mapeamentos(),
        .. ErrosDaOfertaEDaClassificacao.Mapeamentos(),
        .. ErrosDosDocumentosEAtos.Mapeamentos(),
        .. ErrosDaPublicacao.Mapeamentos(),
        .. ErrosDaColetaDeDados.Mapeamentos(),
        .. ErrosDaLeituraDoCongelado.Mapeamentos(),
        .. ErrosDoCronograma.Mapeamentos(),
        .. ErrosDosProcedimentosDeRecurso.Mapeamentos(),
        .. ErrosDaBanca.Mapeamentos(),
        .. ErrosDaFaseDoProcesso.Mapeamentos(),
        .. ErrosDaHomologacaoDasInscricoes.Mapeamentos(),
        .. ErrosDosMotivosDeDecisao.Mapeamentos(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaPublicacaoEmDiante() =>
    [
        .. ErrosDaContagemDoPrazoDeRecurso.Mapeamentos(),
        .. ErrosDaApuracaoDaHomologacao.Mapeamentos(),
        .. ErrosDoFormularioDoRecurso.Mapeamentos(),
        .. ErrosDoEfeitoSuspensivo.Mapeamentos(),
        .. ErrosDaProvaPresencial.Mapeamentos(),
        .. ErrosDaAssinaturaDasFases.Mapeamentos(),
        .. ErrosDaImportacaoDoResultado.Mapeamentos(),
        .. ErrosDoCadastroDeReserva.Mapeamentos(),
        .. ErrosDaManifestacaoDeInteresse.Mapeamentos(),
        .. ErrosDaChamadaDoProcesso.Mapeamentos(),
        .. ErrosDoEnvelopeEDaRetificacao.Mapeamentos(),
        .. ErrosDasCondicoesDaRetificacao.Mapeamentos(),
        .. DaInscricaoEmDiante(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaInscricaoEmDiante() =>
    [
        .. ErrosDosDocumentosExigidos.Mapeamentos(),
        .. ErrosDasOpcoesDoDado.Mapeamentos(),
        .. DoCandidato(),
        .. ErrosDasEscolhasDaResposta.Mapeamentos(),
        .. ErrosDasRegrasDeComprovacao.Mapeamentos(),
        .. ErrosDaAdministracaoDoProcesso.Mapeamentos(),
        .. ErrosDasIntegracoesExternas.Mapeamentos(),
        .. ErrosDoDocumentoDaConfiguracao.Mapeamentos(),
        .. ErrosDoRascunhoDeProcessoSeletivo.Mapeamentos(),
        .. ErrosDaConsultaDeConta.Mapeamentos(),
        .. DoTrabalhoDasBancas(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoTrabalhoDasBancas() =>
    [
        .. ErrosDaComposicaoDaBanca.Mapeamentos(),
        .. ErrosDaFormaDeEncaminhamento.Mapeamentos(),
        .. ErrosDoCadastroDaBanca.Mapeamentos(),
        .. ErrosDaListaDeConferenciaDaAnalise.Mapeamentos(),
        .. ErrosDaPortaria.Mapeamentos(),
        .. ErrosDoAtoDaBanca.Mapeamentos(),
        .. ErrosDaAvaliacaoDaConvocacao.Mapeamentos(),
        .. ErrosDaIndicacaoDaBanca.Mapeamentos(),
        .. ErrosDoParecerDaBanca.Mapeamentos(),
        .. ErrosDaSessaoDaBanca.Mapeamentos(),
        .. DosPareceresEDoJulgamento(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosPareceresEDoJulgamento() =>
    [
        .. ErrosDoReexameDoRecurso.Mapeamentos(),
        .. ErrosDoParecerDaInscricao.Mapeamentos(),
        .. ErrosDoParecerDaClassificacao.Mapeamentos(),
        .. ErrosDoApontamentoDeErro.Mapeamentos(),
        .. ErrosDaVotacaoDaBanca.Mapeamentos(),
        .. ErrosDoResultadoDaChamada.Mapeamentos(),
        .. ErrosDoJulgamentoDeRecurso.Mapeamentos(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoCandidato() =>
        [.. ErrosDaInscricao.Mapeamentos(), .. ErrosDoPreenchimentoDaConvocacao.Mapeamentos(),
         .. ErrosDoRecursoApresentado.Mapeamentos(), .. ErrosDaConfirmacaoDoEmail.Mapeamentos()];
}
