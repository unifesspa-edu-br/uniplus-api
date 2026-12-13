namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens de conferência da banca da etapa seguem a regra da fase: ordem declarada, uma só consulta, recusas acumuladas, mesma chave na mesma linha.</summary>
public sealed class ItensDeConferenciaNasBancasDaEtapaTests
{
    private static readonly Guid TipoDaProva = Guid.CreateVersion7();
    private static readonly TipoBancaView TipoDeEntrevista = new(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Banca de entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.NotaDaEtapa]);
    private static readonly ModalidadeView Ac = Modalidade("AC");

    private static ModalidadeView Modalidade(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, null, "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, null, null, null, null, PredicadoDnf.SemClausula, null, null);

    private static ItemDeConferenciaInput Item(string? chave, string? texto = "Verificar.", IReadOnlyList<string>? modalidades = null) =>
        new(chave, texto) { ModalidadesDaConvocacao = modalidades };

    private static BancaDaEtapaInput Banca(Guid? id, params ItemDeConferenciaInput[] itens) =>
        new(TipoDeEntrevista.Id, null, id) { ItensDeConferencia = itens };

    private static async Task<Result> DeclararAsync(EtapaProcesso etapa, params BancaDaEtapaInput[] bancas)
    {
        IModalidadeReader leitor = Substitute.For<IModalidadeReader>();
        leitor.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([Ac]);
        ModalidadesDaConvocacaoLidas lidas = new(leitor);
        await lidas.LerAsync(bancas.SelectMany(static banca => ModalidadesDaConvocacaoLidas.ListasDaBanca(banca.ModalidadesDaConvocacao, banca.ItensDeConferencia)), CancellationToken.None);
        DeclaracaoDasBancasDaEtapa declaracao = new(
            new LeituraMemoizada<Guid, TipoBancaView>((_, _) => Task.FromResult<TipoBancaView?>(TipoDeEntrevista)), lidas, new ChavesDasBancasDoProcesso());
        EtapaProcessoInput entrada = new("Prova oral", CaraterEtapa.Classificatoria.Codigo(), TipoDaProva, 1, 1m, null, Produtos: [], Bancas: bancas, Recursos: []);

        return await declaracao.DeclararAsync(etapa, entrada, CancellationToken.None);
    }

    private static EtapaProcesso NovaEtapa() => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Prova oral", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(TipoDaProva, "PROVA_ORAL", "Prova oral", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: null),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;

    [Fact(DisplayName = "Os itens da banca da etapa ficam na ordem declarada, com as modalidades copiadas com a origem")]
    public async Task Itens_NaOrdemDeclarada()
    {
        EtapaProcesso etapa = NovaEtapa();

        Result resultado = await DeclararAsync(etapa, Banca(null, Item("b"), Item("a", modalidades: ["AC"])));

        resultado.IsSuccess.Should().BeTrue();
        BancaDaEtapa banca = etapa.Bancas.Single();
        banca.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("b", 1), ("a", 2));
        banca.ItensDeConferencia.Single(static item => item.Chave.Valor == "a").ModalidadesDaConvocacao.Single().OrigemId.Should().Be(Ac.Id);
    }

    [Fact(DisplayName = "A banca devolvida com o id mantém a linha do item de mesma chave e retira o item que não vem mais")]
    public async Task Redeclarar_MantemALinhaDaChave()
    {
        EtapaProcesso etapa = NovaEtapa();
        await DeclararAsync(etapa, Banca(null, Item("a", "Antigo."), Item("b")));
        BancaDaEtapa banca = etapa.Bancas.Single();
        ItemDeConferencia linhaDeA = banca.ItensDeConferencia.Single(static item => item.Chave.Valor == "a");

        Result resultado = await DeclararAsync(etapa, Banca(banca.Id, Item("a", "Novo.")));

        resultado.IsSuccess.Should().BeTrue();
        etapa.Bancas.Single().ItensDeConferencia.Should().ContainSingle().Which.Should().BeSameAs(linhaDeA).And.Match<ItemDeConferencia>(static item => item.Texto == "Novo.");
    }

    [Fact(DisplayName = "Chave repetida e modalidade desconhecida acumulam sob o caminho da banca da etapa, e a etapa não muda")]
    public async Task Recusas_AcumulamSemAlterarAEtapa()
    {
        EtapaProcesso etapa = NovaEtapa();

        Result resultado = await DeclararAsync(etapa, Banca(null, Item("a"), Item("a", modalidades: ["XX"])));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("bancas[0].itensDeConferencia[1].chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida),
            ("bancas[0].itensDeConferencia[1].modalidadesDaConvocacao[0]", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida));
        etapa.Bancas.Should().BeEmpty();
    }
}
