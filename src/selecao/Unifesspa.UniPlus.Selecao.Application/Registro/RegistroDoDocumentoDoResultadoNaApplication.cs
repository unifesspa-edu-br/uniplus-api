namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Commands.AtosDoProcesso;

using Microsoft.Extensions.DependencyInjection;

using Services;
using Services.DocumentosDoResultado;
using Services.MotivoDaEliminacao;

/// <summary>Registra o pedido, a geração e a consulta do documento do resultado.</summary>
internal static class RegistroDoDocumentoDoResultadoNaApplication
{
    internal static void AddDocumentosDoResultado(this IServiceCollection services)
    {
        services.AddScoped<ConferenciaDosAssinantesDoResultado>();
        services.AddScoped<LeituraDaListaDaChamada>();
        services.AddScoped<ConferenciaDaSituacaoDaLista>();
        services.AddScoped<ConferenciaDoPedidoDaLista>();
        services.AddScoped<OrigemDaListaDaChamada>();
        services.AddOrigemDoCalculoDaClassificacao();
        services.AddScoped<OrigensDoDocumento>();
        services.AddScoped<RegistroDoPedidoDoDocumento>();
        services.AddGeracaoDoDocumento();
        services.AddConsultaDoDocumento();
        services.AddRecebimentoDoAssinado();
    }

    private static void AddConsultaDoDocumento(this IServiceCollection services)
    {
        services.AddScoped<AcessoAosArquivosDoResultado>();
        services.AddScoped<DisponibilidadeDosArquivosDoResultado>();
        services.AddScoped<ConsultaDoDocumentoDoResultado>();
        services.AddScoped<ConsultaDaListaDaChamada>();
        services.AddScoped<AberturaDoArquivoDaListaDaChamada>();
        services.AddScoped<ConferenciaDoDocumentoNaPublicacao>();
        services.AddScoped<ConferenciaDosArquivosDoResultado>();
        services.AddScoped<ConsultaDosImpedimentosDaPublicacao>();
    }

    private static void AddRecebimentoDoAssinado(this IServiceCollection services)
    {
        services.AddScoped<DocumentoDoItemQueRecebeAssinatura>();
        services.AddScoped<AssinadoDaListaDaChamada>();
        services.AddScoped<ConferenciaDoAssinadoDaChamada>();
        services.AddScoped<EnvioDaListaAssinada>();
        services.AddScoped<AberturaDoAssinadoDoResultado>();
        services.AddScoped<AberturaDoAssinadoDaLista>();
    }

    private static void AddOrigemDoCalculoDaClassificacao(this IServiceCollection services)
    {
        services.AddScoped<LeituraDosDadosDoDocumento>();
        services.AddScoped<TextoDoMotivo>();
        services.AddScoped<PreliminarDeOrigem>();
        services.AddScoped<MotivosDoPreliminar>();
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
