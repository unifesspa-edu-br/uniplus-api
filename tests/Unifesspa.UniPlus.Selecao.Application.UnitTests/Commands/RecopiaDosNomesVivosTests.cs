namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecopiaDosNomesVivosTests
{
    [Fact]
    public Task Recopiar_TiposRemovidos_PreservaNomesSemRecusa() => ConferirRecopia(false);

    [Fact]
    public Task Recopiar_TiposRenomeados_AtualizaNomesDaFaseEDaBanca() => ConferirRecopia(true);

    [Fact]
    public async Task Recopiar_BancaComMesmoCodigoEOutraOrigem_PreservaNomeGravado()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        BancaRequerida banca = processo.CronogramaFases.Single().BancasRequeridas.First();
        string nome = banca.Tipo.Nome;
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        CatalogoVivo catalogo = await LerCatalogo(processo, servicos, true, outraOrigem: true);
        Result<RecopiadoAoCongelar> resultado = await servicos.Recopia().RecopiarAsync(processo, catalogo, new PrimeiraPublicacao(), MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        banca.Tipo.Nome.Should().Be(nome);
    }

    [Fact]
    public async Task LerCatalogo_FasesDoCronograma_ConsultaCodigosUmaVez()
    {
        ProcessoSeletivo processo = ProcessoComBancasNaFaseENaEtapa();
        ITipoFaseReader fases = Substitute.For<ITipoFaseReader>();
        await LerCatalogo(processo, ServicosDoCongelamentoDeTeste.Para(processo), false, leitorDeFases: fases);
        string codigo = processo.CronogramaFases.Single().Codigo;
        await fases.Received(1).ListarVivasPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 1 && codigos.Contains(codigo)), CancellationToken.None);
    }

    [Fact]
    public async Task LerCatalogo_BancasDaFaseEDaEtapa_ConsultaCodigosDistintosUmaVez()
    {
        ProcessoSeletivo processo = ProcessoComBancasNaFaseENaEtapa();
        ITipoBancaReader bancas = Substitute.For<ITipoBancaReader>();
        await LerCatalogo(processo, ServicosDoCongelamentoDeTeste.Para(processo), false, leitorDeBancas: bancas);
        string codigoDaFase = TipoDeBanca.Entrevista.Codigo();
        string codigoDaEtapa = TipoDeBanca.AnaliseDocumental.Codigo();
        string codigoDeHomologacao = TipoDeBanca.HomologacaoDasInscricoes.Codigo();
        await bancas.Received(1).ListarVivosPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 3 && codigos.Contains(codigoDaFase) && codigos.Contains(codigoDaEtapa) && codigos.Contains(codigoDeHomologacao)), CancellationToken.None);
    }

    private static ProcessoSeletivo ProcessoComBancasNaFaseENaEtapa()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        processo.Etapas.Single().DefinirBancas([
            BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista, ChaveLocal.Criar("entrevista").Value!),
            BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("documental").Value!),
        ]);
        return processo;
    }

    private static async Task ConferirRecopia(bool renomeado)
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida banca = fase.BancasRequeridas.First();
        string nomeDaFase = fase.TipoFaseNome;
        string nomeDaBanca = banca.Tipo.Nome;
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        CatalogoVivo catalogo = await LerCatalogo(processo, servicos, renomeado);
        Result<RecopiadoAoCongelar> resultado = await servicos.Recopia().RecopiarAsync(processo, catalogo, new PrimeiraPublicacao(), MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static erro => erro.Error.Message)));
        fase.TipoFaseNome.Should().Be(renomeado ? "Fase atual" : nomeDaFase);
        banca.Tipo.Nome.Should().Be(renomeado ? "Banca atual" : nomeDaBanca);
    }

    private static async Task<CatalogoVivo> LerCatalogo(ProcessoSeletivo processo, ServicosDoCongelamentoDeTeste servicos, bool renomeado, bool outraOrigem = false, ITipoFaseReader? leitorDeFases = null, ITipoBancaReader? leitorDeBancas = null)
    {
        FaseCronograma fase = processo.CronogramaFases.Single();
        TipoDeBancaCopiado tipo = fase.BancasRequeridas.First().Tipo;
        ITipoFaseReader fases = leitorDeFases ?? Substitute.For<ITipoFaseReader>();
        ITipoBancaReader bancas = leitorDeBancas ?? Substitute.For<ITipoBancaReader>();
        fases.ListarVivasPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(renomeado ? [new TipoFaseView(fase.TipoFaseOrigemId, fase.Codigo, "Fase atual", null, false, false, null, false, false, false, "NA_EXECUCAO")] : []);
        bancas.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(renomeado ? [new TipoBancaView(outraOrigem ? Guid.CreateVersion7() : tipo.OrigemId, tipo.Codigo, "Banca atual", null, null, tipo.Papel, tipo.ExigeDuasOuMaisBancas, tipo.EncerraRecursoNaPrimeiraInstancia, tipo.TiposDeDecisaoJulgados)] : []);
        ConferenciaDoCatalogoEDaProtecao conferencia = new(servicos.CatalogoDeDados, servicos.TiposDocumento, fases, servicos.Modalidades, servicos.ModelosAtivos, bancas);
        return await conferencia.LerAsync(processo, CancellationToken.None);
    }
}
