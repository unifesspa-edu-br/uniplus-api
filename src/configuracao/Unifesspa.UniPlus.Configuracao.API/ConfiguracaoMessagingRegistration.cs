namespace Unifesspa.UniPlus.Configuracao.API;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

using Wolverine;
using Wolverine.Postgresql;

public static class ConfiguracaoMessagingRegistration
{
    public static void ConfigurarRouting(WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.PublishMessage<ModeloDeDocumentoAtivadoEvent>().ToPostgresqlQueue("configuracao-modelos-ao-acervo");
        options.PublishMessage<ArquivoDoModeloConfirmadoEvent>().ToPostgresqlQueue("configuracao-modelos-ao-acervo");
        options.ListenToPostgresqlQueue("configuracao-modelos-ao-acervo");
        options.Policies.Add<ReentregaDaCopiaDoModelo>();
    }
}
