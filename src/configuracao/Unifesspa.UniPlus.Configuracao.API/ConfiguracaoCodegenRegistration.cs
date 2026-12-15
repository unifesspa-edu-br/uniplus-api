namespace Unifesspa.UniPlus.Configuracao.API;

using System.Diagnostics.CodeAnalysis;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Selecao.Contracts;

using Wolverine;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

/// <summary>
/// Opt-ins de codegen Wolverine do módulo Configuração (ADR-0098): portas de implementação interna
/// que o código gerado resolve do contêiner, sob <c>ServiceLocationPolicy.NotAllowed</c>. A unidade
/// de trabalho é declarada uma vez, em <c>MonolitoCodegenRegistration</c>. Composto pelo host no
/// <c>configureRouting</c>; o helper compartilhado permanece agnóstico dos tipos do módulo.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "Referenciado pelo composition root (host do monólito modular) fora deste assembly.")]
public static class ConfiguracaoCodegenRegistration
{
    /// <summary>Fila da reconferência dos arquivos de modelo.</summary>
    public const string FilaDeReconferenciaDoModelo = "configuracao-reconferencia-modelo";

    /// <summary>
    /// Aplica os opt-ins de codegen da Configuração ao <paramref name="opts"/>.
    /// </summary>
    public static void ConfigurarCodegenWolverine(WolverineOptions opts)
    {
        ArgumentNullException.ThrowIfNull(opts);
        UsarServiceLocationNosLeitores(opts);
        UsarServiceLocationNaAutorizacao(opts);
        UsarServiceLocationNasListasDeConferencia(opts);
        UsarServiceLocationNoCadastroDeAssinantes(opts);
        ConfigurarVerificacaoDosArquivos(opts);
        opts.PublishMessage<ConferirVerificacaoDoArquivoDoModelo>()
            .ToPostgresqlQueue(FilaDeReconferenciaDoModelo)
            .CustomizeOutgoing(static envelope => envelope.ScheduleDelayed(ReconferenciaDaVerificacao.Atraso));
        opts.ListenToPostgresqlQueue(FilaDeReconferenciaDoModelo);
        opts.PublishMessage<RemoverArquivoDoModelo>().ToPostgresqlQueue("configuracao-remocao-arquivo-modelo");
        opts.ListenToPostgresqlQueue("configuracao-remocao-arquivo-modelo");
    }

    private static void ConfigurarVerificacaoDosArquivos(WolverineOptions opts)
    {
        opts.ListenToRabbitQueue(Unifesspa.UniPlus.Verificador.Contratos.FilasDaVerificacao.ResultadosConfiguracao,
                fila => fila.QueueType = Wolverine.RabbitMQ.Internal.QueueType.quorum)
            .AddStickyHandler(typeof(RegistrarResultadoDaVerificacaoDoArquivoDoModeloHandler));
        opts.Policies.Add<ReentregaDoResultadoDaVerificacaoDaConfiguracao>();
        opts.Policies.Add<TransacaoDosArquivosDoModeloDeDocumento>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IArmazenamentoDosArquivosVerificados>();
    }

    private static void UsarServiceLocationNosLeitores(WolverineOptions opts)
    {
        // O leitor do catálogo de dados para a consulta pública é injetado nos handlers de query e sua
        // implementação é internal — o codegen do Wolverine não a instancia
        // diretamente, então o service location é o opt-in sancionado (ADR-0098),
        // mesmo mecanismo dos readers cross-módulo consumidos pela Seleção.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IModeloDeDocumentoRepository>();
        // O consumidor da cópia e a consulta pública usam a porta implementada pelo acervo interno.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAcervoDosModelos>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IDadoCandidatoDoCatalogoReader>();

        // A escrita do modelo de formulário confere os termos e o tipo de processo pelos mesmos
        // leitores que a Seleção usa, também internal.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITermoConsentimentoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITipoProcessoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IProcessosQueCitamCadastroReader>();
    }

    private static void UsarServiceLocationNoCadastroDeAssinantes(WolverineOptions opts)
    {
        // O cadastro de assinantes e a leitura da unidade de agora (sem cache) têm implementação interna e são injetados
        // nos handlers de assinantes (ADR-0098).
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRepositorioDosAssinantes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnidadeReader>();
    }

    private static void UsarServiceLocationNaAutorizacao(WolverineOptions opts)
    {
        // O verificador de acesso e a leitura dos titulares têm implementação interna, que o código gerado não
        // consegue construir de outro assembly (ADR-0098).
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IVerificadorDeAcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITitularesDaPermissao>();
    }

    private static void UsarServiceLocationNasListasDeConferencia(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IListaDeConferenciaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAcessoParaConfigurarOProcesso>();
    }
}
