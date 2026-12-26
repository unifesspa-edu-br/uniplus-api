namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Microsoft.Extensions.DependencyInjection;

using Services.AcessoPelaBanca;
using Services.AgendaDasBancas;

internal static class RegistroDaAgendaDasBancasNaApplication
{
    internal static void AddAgendaDasBancas(this IServiceCollection services)
    {
        services.AddScoped<TravasDaAgenda>();
        services.AddScoped<AcessoAAgendaSobTrava>();
        services.AddScoped<LeituraDasRegrasDaChamada>();
        services.AddScoped<LocalDaSessaoPresencial>();
        services.AddScoped<SessaoParaAlterar>();
        services.AddScoped<GravacaoDaAgenda>();
        services.AddScoped<AgendamentoDaSessao>();
        services.AddScoped<AlteracaoDosDadosDaSessao>();
        services.AddScoped<InclusaoDeParticipantesNaSessao>();
        services.AddScoped<InformacaoDosLinksDaSessao>();
        services.AddScoped<MotivosDaFaltaNaChamada>();
        services.AddScoped<PreparoDasPresencas>();
        services.AddScoped<LeituraParaRegistrarPresencas>();
        services.AddScoped<RegistroDasPresencas>();
        AddConsultaDaAgenda(services);
    }

    private static void AddConsultaDaAgenda(IServiceCollection services)
    {
        services.AddScoped<ResolvedorDoAtoDaAgendaDasBancas>();
        services.AddScoped<CapacidadesNaAgendaDasBancas>();
        services.AddScoped<ToleranciaDaPessoaNaSessao>();
        services.AddScoped<NomesNaAgenda>();
        services.AddScoped<PresencasParaQuemConduz>();
        services.AddScoped<LeituraDasPessoasDaPagina>();
        services.AddScoped<ListagemDasSessoes>();
        services.AddScoped<ResumoDasSessoes>();
        services.AddScoped<AberturaDosLinksDaSessao>();
        services.AddScoped<SessoesDaPessoaConvocada>();
    }
}
