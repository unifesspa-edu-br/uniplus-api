namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Services.AcessoPelaBanca;
using Services.AgendaDasBancas;
using Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Application.Abstractions.Email;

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
        services.AddScoped<PreparoDoMotivoDaRemarcacao>();
        AddAlteracoesDaSessao(services);
        AddRegistroDasPresencas(services);
        AddConsultaDaAgenda(services);
        AddAvisoDaSessao(services);
    }

    private static void AddAlteracoesDaSessao(IServiceCollection services)
    {
        services.AddScoped<AgendamentoDaSessao>();
        services.AddScoped<AlteracaoDosDadosDaSessao>();
        services.AddScoped<InclusaoDeParticipantesNaSessao>();
        services.AddScoped<InformacaoDosLinksDaSessao>();
        services.AddScoped<ConvidadosDasSalas>();
        services.AddScoped<EnvioDosConvites>();
        services.AddScoped<TrabalhoNaSala>();
        services.AddScoped<TomadaDaPosseDasSalas>();
        services.AddScoped<RegistroDoTrabalhoNasSalas>();
        services.AddScoped<IAtualizacaoDasSalas, AtualizacaoDasSalas>();
    }

    private static void AddAvisoDaSessao(IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFinalidadesDeEmailDoModulo, FinalidadesDeEmailDaSelecao>());
        services.AddSingleton<MetricasDoAvisoDaSessao>();
        services.AddScoped<DestinatarioDoAvisoDaSessao>();
        services.AddScoped<MontagemDoAvisoDaSessao>();
        services.AddScoped<AvisoDaSessaoDoParticipante>();
    }

    private static void AddRegistroDasPresencas(IServiceCollection services)
    {
        services.AddScoped<MotivosDaFaltaNaChamada>();
        services.AddScoped<PreparoDasPresencas>();
        services.AddScoped<LeituraParaRegistrarPresencas>();
        services.AddScoped<RegistroDasPresencas>();
        services.AddScoped<RegistroDasPresencasDaChamada>();
    }

    private static void AddConsultaDaAgenda(IServiceCollection services)
    {
        services.AddScoped<ResolvedorDoAtoDaAgendaDasBancas>();
        services.AddScoped<CapacidadesNaAgendaDasBancas>();
        services.AddScoped<ToleranciaDaPessoaNaSessao>();
        services.AddScoped<NomesNaAgenda>();
        services.AddScoped<OfertasNaAgenda>();
        services.AddScoped<GmailDasConvocacoes>();
        services.AddScoped<PresencasParaQuemConduz>();
        services.AddScoped<LeituraDasPessoasDaPagina>();
        services.AddScoped<ListagemDasSessoes>();
        services.AddScoped<ResumoDasSessoes>();
        services.AddScoped<AberturaDosLinksDaSessao>();
        services.AddScoped<SessoesDaPessoaConvocada>();
    }
}
