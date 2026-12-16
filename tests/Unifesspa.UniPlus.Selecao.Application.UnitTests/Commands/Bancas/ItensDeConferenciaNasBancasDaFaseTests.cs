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

/// <summary>Os itens de conferência da banca da fase são copiados na ordem declarada, e as recusas acumulam.</summary>
public sealed class ItensDeConferenciaNasBancasDaFaseTests
{
    private const string CampoDaBanca = "fases[0].bancasRequeridas[0]";

    private static readonly TipoBancaView TipoDocumental = new(Guid.CreateVersion7(), TipoDeBanca.AnaliseDocumental, "Banca de análise documental", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.AnaliseDocumental]);
    private static readonly ModalidadeView Ac = Modalidade("AC");
    private static readonly ModalidadeView AcPcd = Modalidade("AC_PCD");

    private static ModalidadeView Modalidade(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, null, "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, null, null, null, null, PredicadoDnf.SemClausula, null, null);

    private static ItemDeConferenciaInput Item(string? chave, string? texto = "Verificar o documento.") =>
        new(chave, texto);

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

    private static BancaRequeridaInput Banca(IReadOnlyList<ItemDeConferenciaInput>? itens, IReadOnlyList<string>? modalidades = null) =>
        new(TipoDocumental.Id, [], RegrasDeDeliberacaoDeTeste.Valida()) { ModalidadesDaConvocacao = modalidades ?? ["AC"], ItensDeConferencia = itens };

    private static async Task<Result<List<BancaMontada<BancaRequerida>>>> MontarAsync(params BancaRequeridaInput[] bancas)
    {
        (MontagemDasBancasDaFase montagem, CadastrosDasFases cadastros, _) = Preparar();
        await cadastros.ModalidadesDaConvocacao.LerAsync(
            bancas.Select(static banca => banca.ModalidadesDaConvocacao), CancellationToken.None);

        return await montagem.MontarAsync(Fase(bancas), 0, [], CancellationToken.None);
    }

    private static FaseCronogramaInput Fase(params BancaRequeridaInput[] bancas) => new(
        Ordem: 1, TipoFaseId: Guid.CreateVersion7(), Inicio: null, Fim: null, Produtos: [], BancasRequeridas: bancas, RegraRecurso: null)
    {
        NoMesmoMomentoDaAnterior = false,
    };

    [Fact(DisplayName = "Os itens são gravados na ordem declarada, com posição a partir de 1")]
    public async Task Validos_NaOrdemDeclarada()
    {
        ConferenciaDaBancaDeclarada banca = (await MontarAsync(Banca([Item("segundo"), Item("primeiro", "Outro texto.")], ["AC", "AC_PCD"]))).Value!.Single().Conferencia;

        banca.Itens.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("segundo", 1), ("primeiro", 2));
    }

    [Fact(DisplayName = "Omitir os itens deixa a banca sem itens")]
    public async Task Ausente_EVazia_SaoDiferentes()
    {
        List<ConferenciaDaBancaDeclarada> bancas = (await MontarAsync(Banca(null), Banca([Item("a"), Item("b")]))).Value!.Select(static montada => montada.Conferencia).ToList();

        bancas[0].Itens.Should().BeEmpty();
        bancas[1].Itens.Select(static item => item.Chave.Valor).Should().Equal("a", "b");
    }

    [Fact(DisplayName = "O texto no limite é aceito e o texto acima dele é recusado como acima do limite")]
    public async Task Texto_NoLimiteEAcima()
    {
        (await MontarAsync(Banca([Item("a", new string('x', 500))]))).IsSuccess.Should().BeTrue();

        Result<List<BancaMontada<BancaRequerida>>> recusado = await MontarAsync(Banca([Item("a", new string('x', 501))]));

        FieldError erro = recusado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be($"{CampoDaBanca}.itensDeConferencia[0].texto");
        erro.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite);
    }

    [Fact(DisplayName = "Chave inválida, chave repetida e texto vazio acumulam na posição de cada item, na declaração")]
    public async Task Forma_AcumulaAntesDasModalidades()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await MontarAsync(Banca(
            [Item("Invalida"), Item("a"), Item("a", " "), Item("b")]));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"{CampoDaBanca}.itensDeConferencia[0].chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ($"{CampoDaBanca}.itensDeConferencia[2].chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida),
            ($"{CampoDaBanca}.itensDeConferencia[2].texto", DocumentoDaConfiguracaoErrorCodes.ValorInvalido));
    }

}
