namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Microsoft.Extensions.DependencyInjection;

using Services;
using Services.DocumentosDoResultado;

/// <summary>Registra o pedido, a geração e a consulta do documento do resultado.</summary>
internal static class RegistroDoDocumentoDoResultadoNaApplication
{
    internal static void AddDocumentosDoResultado(this IServiceCollection services)
    {
        services.AddScoped<ConferenciaDosAssinantesDoResultado>();
        services.AddOrigemDoCalculoDaClassificacao();
        services.AddScoped<OrigensDoDocumento>();
        services.AddScoped<RegistroDoPedidoDoDocumento>();
        services.AddGeracaoDoDocumento();
        services.AddConsultaDoDocumento();
    }

    private static void AddConsultaDoDocumento(this IServiceCollection services)
    {
        services.AddScoped<AcessoAosArquivosDoResultado>();
        services.AddScoped<ConsultaDoDocumentoDoResultado>();
        services.AddScoped<ConferenciaDoDocumentoNaPublicacao>();
        services.AddScoped<ConsultaDosImpedimentosDaPublicacao>();
    }

    private static void AddOrigemDoCalculoDaClassificacao(this IServiceCollection services)
    {
        services.AddScoped<LeituraDosDadosDoDocumento>();
        services.AddScoped<ConferenciaDoCalculoDoDocumento>();
        services.AddScoped<ConferenciaDoPedidoDoDocumento>();
        services.AddScoped<OrigemDoCalculoDaClassificacao>();
    }

    private static void AddGeracaoDoDocumento(this IServiceCollection services)
    {
        services.AddScoped<ConferenciaDosDadosDoDocumento>();
        services.AddScoped<MontagemDosArquivosDoDocumento>();
        services.AddScoped<GravacaoDosArquivosDoDocumento>();
        services.AddScoped<FimDaGeracaoDoDocumento>();
        services.AddScoped<GeracaoDoDocumentoDoResultado>();
    }
}
