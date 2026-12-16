namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As modalidades da convocação das bancas da fase são lidas numa só consulta, copiadas com a origem, e as recusas acumulam com as demais.</summary>
public sealed class ModalidadesDaConvocacaoNasBancasDaFaseTests
{
    private static readonly TipoBancaView TipoDocumental = new(Guid.CreateVersion7(), TipoDeBanca.AnaliseDocumental, "Banca de análise documental", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.AnaliseDocumental]);
    private static readonly ModalidadeView Ac = Modalidade("AC");
    private static readonly ModalidadeView AcPcd = Modalidade("AC_PCD");

    private static ModalidadeView Modalidade(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, null, "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, null, null, null, null, PredicadoDnf.SemClausula, null, null);

    private static BancaRequeridaInput Banca(IReadOnlyList<string>? modalidades) =>
        new(TipoDocumental.Id, [], RegrasDeDeliberacaoDeTeste.Valida()) { ModalidadesDaConvocacao = modalidades };

    private static (MontagemDasBancasDaFase Montagem, CadastrosDasFases Cadastros, IModalidadeReader Leitor) Preparar()
    {
        ITipoBancaReader tipos = Substitute.For<ITipoBancaReader>();
        tipos.ObterPorIdAsync(TipoDocumental.Id, Arg.Any<CancellationToken>()).Returns(TipoDocumental);
        IModalidadeReader leitor = Substitute.For<IModalidadeReader>();
        leitor.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([Ac, AcPcd]);
        CadastrosDasFases cadastros = new(
            Substitute.For<ITipoFaseReader>(), Substitute.For<IResolvedorDaUnidadeResponsavel>(), tipos,
            Substitute.For<ICategoriaDocumentoReader>(), Substitute.For<IRegraCatalogoReader>(), Substitute.For<IDadoCandidatoReader>(), leitor);

        return (new MontagemDasBancasDaFase(cadastros, new ChavesDasBancasDoProcesso(), CenarioDoCronogramaDeFases.NovoProcessoEmRascunho()), cadastros, leitor);
    }

    private static async Task<Result<List<BancaMontada<BancaRequerida>>>> MontarAsync(params BancaRequeridaInput[] bancas)
    {
        (MontagemDasBancasDaFase montagem, CadastrosDasFases cadastros, _) = Preparar();
        await cadastros.ModalidadesDaConvocacao.LerAsync(bancas.Select(static banca => banca.ModalidadesDaConvocacao), CancellationToken.None);

        return await montagem.MontarAsync(Fase(bancas), 0, [], CancellationToken.None);
    }

    private static FaseCronogramaInput Fase(params BancaRequeridaInput[] bancas) => new(
        Ordem: 1, TipoFaseId: Guid.CreateVersion7(), Inicio: null, Fim: null, Produtos: [], BancasRequeridas: bancas, RegraRecurso: null)
    {
        NoMesmoMomentoDaAnterior = false,
    };

    [Fact(DisplayName = "As modalidades declaradas são copiadas com o código e o identificador de origem")]
    public async Task Declaradas_CopiamCodigoEOrigem()
    {
        ConferenciaDaBancaDeclarada banca = (await MontarAsync(Banca(["AC_PCD", "AC"]))).Value!.Single().Conferencia;

        banca.Modalidades!.Select(static m => (m.Codigo, m.OrigemId)).Should().BeEquivalentTo([("AC", Ac.Id), ("AC_PCD", AcPcd.Id)]);
    }

    [Fact(DisplayName = "A lista ausente e a vazia são recusadas no campo de cada banca")]
    public async Task AusenteEVazia_SaoRecusadas()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await MontarAsync(Banca(null), Banca([]));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].bancasRequeridas[0].modalidadesDaConvocacao", BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria),
            ("fases[0].bancasRequeridas[1].modalidadesDaConvocacao", BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria));
    }

    [Fact]
    public async Task Handle_BancaSemLista_RecusaNoCampoDaFase()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho();
        cenario.Relogio = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        cenario.TipoBancaReader.ObterPorIdAsync(TipoDocumental.Id, Arg.Any<CancellationToken>()).Returns(TipoDocumental);
        FaseCronogramaInput fase = cenario.CadastrarFase(FasesDoCronogramaDeTeste.TipoFaseDoResultadoFinal()) with { BancasRequeridas = [Banca(null)] };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.Errors.Should().Contain(erro => erro.Field == "fases[0].bancasRequeridas[0].modalidadesDaConvocacao"
            && erro.Error.Code == BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria);
        await cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Todas as bancas da gravação usam uma só consulta ao cadastro, com os códigos distintos")]
    public async Task VariasBancas_UmaSoConsulta()
    {
        (MontagemDasBancasDaFase montagem, CadastrosDasFases cadastros, IModalidadeReader leitor) = Preparar();
        BancaRequeridaInput[] bancas = [Banca(["AC", "AC_PCD"]), Banca(["AC"])];

        await cadastros.ModalidadesDaConvocacao.LerAsync(bancas.Select(static banca => banca.ModalidadesDaConvocacao), CancellationToken.None);
        await montagem.MontarAsync(Fase(bancas), 0, [], CancellationToken.None);

        await leitor.Received(1).ListarVivosPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 2), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem nenhum código declarado, o cadastro não é consultado")]
    public async Task SemCodigos_NaoConsulta()
    {
        (_, CadastrosDasFases cadastros, IModalidadeReader leitor) = Preparar();

        await cadastros.ModalidadesDaConvocacao.LerAsync([null, []], CancellationToken.None);

        await leitor.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "Código desconhecido e repetido acumulam sob o caminho de cada banca, na ordem das bancas")]
    public async Task Recusas_AcumulamSobOCaminhoDeCadaBanca()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await MontarAsync(Banca(["XX"]), Banca(["AC", "AC"]));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].bancasRequeridas[0].modalidadesDaConvocacao[0]", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida),
            ("fases[0].bancasRequeridas[1].modalidadesDaConvocacao[1]", BancaErrorCodes.ModalidadeDaConvocacaoRepetida));
    }
}
