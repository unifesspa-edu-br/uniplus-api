namespace Unifesspa.UniPlus.Configuracao.Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;

/// <summary>
/// Registra a infraestrutura do módulo Configuracao: os repositórios e os leitores cross-módulo (ADR-0056). O contexto e
/// a unidade de trabalho vêm da persistência única do monólito.
/// </summary>
public static class ConfiguracaoInfrastructureRegistration
{
    public static IServiceCollection AddConfiguracaoInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        AdicionarRepositoriosDaOferta(services);
        services.AddScoped<IAcervoDosModelos>(sp => new AcervoDosModelosService(
            () => sp.GetRequiredService<IStorageService>(), sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ArquivosVerificadosOptions>>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AcervoPublicoOptions>>()));
        AdicionarRepositoriosDosDocumentosEDoAtendimento(services);
        AdicionarRepositoriosDoProcesso(services);
        AdicionarRepositoriosDoCatalogoDeDados(services);
        AdicionarLeitoresDosCadastros(services);
        AdicionarLeitoresDoProcesso(services);
        services.AddEmissorDasContas();
        return services;
    }

    // Os cadastros da oferta de vagas: campi, locais, cursos, ofertas e modalidades, e as bases da reserva e do FADA.
    private static void AdicionarRepositoriosDaOferta(IServiceCollection services)
    {
        services.AddScoped<ICampusRepository, CampusRepository>();
        services.AddScoped<ILocalOfertaRepository, LocalOfertaRepository>();
        services.AddScoped<ICursoRepository, CursoRepository>();
        services.AddScoped<IOfertaCursoRepository, OfertaCursoRepository>();
        services.AddScoped<IModalidadeRepository, ModalidadeRepository>();
        services.AddScoped<IReferenciaReservaDemograficaRepository, ReferenciaReservaDemograficaRepository>();
        services.AddScoped<IPesoAreaEnemRepository, PesoAreaEnemRepository>();
        services.AddScoped<IBaseLegalDoFadaRepository, BaseLegalDoFadaRepository>();
    }

    private static void AdicionarRepositoriosDosDocumentosEDoAtendimento(IServiceCollection services)
    {
        services.AddScoped<IModeloDeDocumentoRepository, ModeloDeDocumentoRepository>();
        services.AddScoped<ITipoDocumentoRepository, TipoDocumentoRepository>();
        services.AddScoped<ICategoriaDocumentoRepository, CategoriaDocumentoRepository>();
        services.AddScoped<ICondicaoAtendimentoRepository, CondicaoAtendimentoRepository>();
        services.AddScoped<IRecursoAcessibilidadeRepository, RecursoAcessibilidadeRepository>();
        services.AddScoped<ITipoDeficienciaRepository, TipoDeficienciaRepository>();
    }

    // O desenho do processo seletivo: fases, bancas, tipos de processo e de etapa, calendário, termos e formulários.
    private static void AdicionarRepositoriosDoProcesso(IServiceCollection services)
    {
        services.AddScoped<ITipoFaseRepository, TipoFaseRepository>();
        services.AddScoped<ITipoBancaRepository, TipoBancaRepository>();
        services.AddScoped<ITipoProcessoRepository, TipoProcessoRepository>();
        services.AddScoped<ITipoEtapaRepository, TipoEtapaRepository>();
        services.AddScoped<ITipoConceitoRepository, TipoConceitoRepository>();
        services.AddScoped<IPrecedenciaFaseRepository, PrecedenciaFaseRepository>();
        services.AddScoped<ICalendarioDiasUteisRepository, CalendarioDiasUteisRepository>();
        services.AddScoped<ITermoConsentimentoRepository, TermoConsentimentoRepository>();
        services.AddScoped<IModeloFormularioRepository, ModeloFormularioRepository>();
        services.AddScoped<IListaDeConferenciaRepository, ListaDeConferenciaRepository>();
    }

    // Os dados do candidato e os registros só acrescentados da aprovação da proteção do catálogo de tipos de documento
    // e de dados do candidato.
    private static void AdicionarRepositoriosDoCatalogoDeDados(IServiceCollection services)
    {
        services.AddScoped<IDadoCandidatoRepository, DadoCandidatoRepository>();
        services.AddScoped<IAtoDaProtecaoDoCatalogoRepository, AtoDaProtecaoDoCatalogoRepository>();
        services.AddScoped<IManifestacaoDaProtecaoRepository, ManifestacaoDaProtecaoRepository>();
        services.AddScoped<IRepositorioDosAssinantes, RepositorioDosAssinantes>();
    }

    // Leitores cross-módulo (ADR-0056) dos cadastros da oferta, dos documentos e do atendimento.
    private static void AdicionarLeitoresDosCadastros(IServiceCollection services)
    {
        services.AddScoped<IReferenciaReservaDemograficaReader, ReferenciaReservaDemograficaReader>();
        services.AddScoped<IPesoAreaEnemReader, PesoAreaEnemReader>();
        services.AddScoped<IBaseLegalDoFadaReader, BaseLegalDoFadaReader>();
        services.AddScoped<IModalidadeReader, ModalidadeReader>();
        services.AddScoped<IOfertaCursoReader, OfertaCursoReader>();
        services.AddScoped<ITipoDocumentoReader, TipoDocumentoReader>();
        services.AddScoped<IModeloDeDocumentoAtivoReader, ModeloDeDocumentoAtivoReader>();
        services.AddScoped<ICategoriaDocumentoReader, CategoriaDocumentoReader>();
        services.AddScoped<ICondicaoAtendimentoReader, CondicaoAtendimentoReader>();
        services.AddScoped<IRecursoAcessibilidadeReader, RecursoAcessibilidadeReader>();
        services.AddScoped<ITipoDeficienciaReader, TipoDeficienciaReader>();
    }

    // Leitores cross-módulo (ADR-0056) do desenho do processo seletivo e do catálogo de dados do candidato.
    private static void AdicionarLeitoresDoProcesso(IServiceCollection services)
    {
        services.AddScoped<ITipoFaseReader>(sp => new TipoFaseReader(sp.GetRequiredService<UniPlusDbContext>()));
        services.AddScoped<ITipoBancaReader, TipoBancaReader>();
        services.AddScoped<ITipoProcessoReader, TipoProcessoReader>();
        services.AddScoped<ITipoEtapaReader, TipoEtapaReader>();
        services.AddScoped<IListaDeConferenciaReader, ListaDeConferenciaReader>();
        services.AddScoped<IPrecedenciaFaseReader, PrecedenciaFaseReader>();
        services.AddScoped<ICalendarioVigenteReader>(sp => new CalendarioVigenteReader(sp.GetRequiredService<UniPlusDbContext>()));
        services.AddScoped<ITermoConsentimentoReader, TermoConsentimentoReader>();
        services.AddScoped<IModeloFormularioReader, ModeloFormularioReader>();
        services.AddScoped<IDadoCandidatoReader, DadoCandidatoReader>();
        services.AddScoped<IDadoCandidatoDoCatalogoReader, DadoCandidatoReader>();
        services.AddScoped<IAssinanteReader, AssinanteReader>();
    }
}
