namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens de conferência da banca da fase são copiados na ordem declarada, com as modalidades lidas numa só consulta, e as recusas acumulam.</summary>
public sealed class ItensDeConferenciaNasBancasDaFaseTests
{
    private const string CampoDaBanca = "fases[0].bancasRequeridas[0]";

    private static readonly TipoBancaView TipoDocumental = new(Guid.CreateVersion7(), TipoDeBanca.AnaliseDocumental, "Banca de análise documental", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.AnaliseDocumental]);
    private static readonly ModalidadeView Ac = Modalidade("AC");
    private static readonly ModalidadeView AcPcd = Modalidade("AC_PCD");

    private static ModalidadeView Modalidade(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, null, "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, null, null, null, null, PredicadoDnf.SemClausula, null, null);

    private static ItemDeConferenciaInput Item(string? chave, string? texto = "Verificar o documento.", IReadOnlyList<string>? modalidades = null) =>
        new(chave, texto) { ModalidadesDaConvocacao = modalidades };

    private static (MontagemDasBancasDaFase Montagem, CadastrosDasFases Cadastros, IModalidadeReader Leitor) Preparar()
    {
        ITipoBancaReader tipos = Substitute.For<ITipoBancaReader>();
        tipos.ObterPorIdAsync(TipoDocumental.Id, Arg.Any<CancellationToken>()).Returns(TipoDocumental);
        IModalidadeReader leitor = Substitute.For<IModalidadeReader>();
        leitor.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([Ac, AcPcd]);
        CadastrosDasFases cadastros = new(
            Substitute.For<ITipoFaseReader>(), Substitute.For<IResolvedorDaUnidadeResponsavel>(), tipos,
            Substitute.For<ICategoriaDocumentoReader>(), Substitute.For<IRegraCatalogoReader>(), Substitute.For<IDadoCandidatoReader>(), leitor);

        return (new MontagemDasBancasDaFase(cadastros, new ChavesDasBancasDoProcesso()), cadastros, leitor);
    }

    private static BancaRequeridaInput Banca(IReadOnlyList<ItemDeConferenciaInput>? itens, IReadOnlyList<string>? modalidades = null) =>
        new(TipoDocumental.Id, [], RegrasDeDeliberacaoDeTeste.Valida()) { ModalidadesDaConvocacao = modalidades, ItensDeConferencia = itens };

    private static async Task<Result<List<BancaRequerida>>> MontarAsync(params BancaRequeridaInput[] bancas)
    {
        (MontagemDasBancasDaFase montagem, CadastrosDasFases cadastros, _) = Preparar();
        await cadastros.ModalidadesDaConvocacao.LerAsync(
            bancas.SelectMany(static banca => ModalidadesDaConvocacaoLidas.ListasDaBanca(banca.ModalidadesDaConvocacao, banca.ItensDeConferencia)), CancellationToken.None);

        return await montagem.MontarAsync(Fase(bancas), 0, [], CancellationToken.None);
    }

    private static FaseCronogramaInput Fase(params BancaRequeridaInput[] bancas) => new(
        Ordem: 1, TipoFaseId: Guid.CreateVersion7(), Inicio: null, Fim: null, Produtos: [], BancasRequeridas: bancas, RegraRecurso: null)
    {
        NoMesmoMomentoDaAnterior = false,
    };

    [Fact(DisplayName = "Os itens são gravados na ordem declarada, com posição a partir de 1 e as modalidades copiadas com a origem")]
    public async Task Validos_NaOrdemDeclarada()
    {
        BancaRequerida banca = (await MontarAsync(Banca([Item("segundo"), Item("primeiro", "Outro texto.", ["AC_PCD", "AC"])], ["AC", "AC_PCD"]))).Value!.Single();

        banca.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("segundo", 1), ("primeiro", 2));
        ItemDeConferencia comFiltro = banca.ItensDeConferencia.Single(static item => item.FiltroDeModalidadesDeclarado);
        comFiltro.ModalidadesDaConvocacao.Select(static m => (m.Codigo, m.OrigemId)).Should().BeEquivalentTo([("AC", Ac.Id), ("AC_PCD", AcPcd.Id)]);
    }

    [Fact(DisplayName = "Omitir os itens deixa a banca sem itens; no item, omitir as modalidades não declara o filtro e a lista vazia declara nenhuma")]
    public async Task Ausente_EVazia_SaoDiferentes()
    {
        List<BancaRequerida> bancas = (await MontarAsync(Banca(null), Banca([Item("a"), Item("b", modalidades: [])]))).Value!;

        bancas[0].ItensDeConferencia.Should().BeEmpty();
        bancas[1].ItensDeConferencia.Select(static item => item.FiltroDeModalidadesDeclarado).Should().Equal(false, true);
        bancas[1].ItensDeConferencia.Should().OnlyContain(static item => item.ModalidadesDaConvocacao.Count == 0);
    }

    [Fact(DisplayName = "O texto no limite é aceito e o texto acima dele é recusado como acima do limite")]
    public async Task Texto_NoLimiteEAcima()
    {
        (await MontarAsync(Banca([Item("a", new string('x', 500))]))).IsSuccess.Should().BeTrue();

        Result<List<BancaRequerida>> recusado = await MontarAsync(Banca([Item("a", new string('x', 501))]));

        FieldError erro = recusado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be($"{CampoDaBanca}.itensDeConferencia[0].texto");
        erro.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite);
    }

    [Fact(DisplayName = "Chave inválida, chave repetida e texto vazio acumulam na posição de cada item, antes das recusas das modalidades")]
    public async Task Forma_AcumulaAntesDasModalidades()
    {
        Result<List<BancaRequerida>> resultado = await MontarAsync(Banca(
            [Item("Invalida"), Item("a", modalidades: ["XX"]), Item("a", " "), Item("b", modalidades: ["AC", "AC"])]));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"{CampoDaBanca}.itensDeConferencia[0].chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ($"{CampoDaBanca}.itensDeConferencia[2].chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida),
            ($"{CampoDaBanca}.itensDeConferencia[2].texto", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ($"{CampoDaBanca}.itensDeConferencia[1].modalidadesDaConvocacao[0]", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida),
            ($"{CampoDaBanca}.itensDeConferencia[3].modalidadesDaConvocacao[1]", BancaErrorCodes.ModalidadeDaConvocacaoRepetida));
    }

    [Fact(DisplayName = "As modalidades da banca e as dos itens usam uma só consulta ao cadastro, com os códigos distintos")]
    public async Task BancaEItens_UmaSoConsulta()
    {
        (MontagemDasBancasDaFase montagem, CadastrosDasFases cadastros, IModalidadeReader leitor) = Preparar();
        BancaRequeridaInput banca = Banca([Item("a", modalidades: ["AC_PCD"]), Item("b", modalidades: ["AC"])], ["AC"]);

        await cadastros.ModalidadesDaConvocacao.LerAsync(ModalidadesDaConvocacaoLidas.ListasDaBanca(banca.ModalidadesDaConvocacao, banca.ItensDeConferencia), CancellationToken.None);
        await montagem.MontarAsync(Fase(banca), 0, [], CancellationToken.None);

        await leitor.Received(1).ListarVivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 2), Arg.Any<CancellationToken>());
    }
}
