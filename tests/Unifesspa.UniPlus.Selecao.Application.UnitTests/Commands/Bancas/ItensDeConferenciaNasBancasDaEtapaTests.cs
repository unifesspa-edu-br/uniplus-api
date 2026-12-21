namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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

    private static ItemDeConferenciaInput Item(string? chave, string? texto = "Verificar.") =>
        new(chave, texto);

    private static BancaDaEtapaInput Banca(Guid? id, params ItemDeConferenciaInput[] itens) =>
        new(TipoDeEntrevista.Id, null, id) { ModalidadesDaConvocacao = ["AC"], ItensDeConferencia = itens };

    private static async Task<Result<List<BancaMontada<BancaDaEtapa>>>> DeclararAsync(EtapaProcesso etapa, params BancaDaEtapaInput[] bancas)
    {
        IModalidadeReader leitor = Substitute.For<IModalidadeReader>();
        leitor.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([Ac]);
        ModalidadesDaConvocacaoLidas lidas = new(leitor);
        await lidas.LerAsync(bancas.Select(static banca => banca.ModalidadesDaConvocacao), CancellationToken.None);
        DeclaracaoDasBancasDaEtapa declaracao = new(
            new LeituraMemoizada<Guid, TipoBancaView>((_, _) => Task.FromResult<TipoBancaView?>(TipoDeEntrevista)), lidas, new ChavesDasBancasDoProcesso(), CatalogoDasBancasDeTeste.Catalogos(), CatalogoDasBancasDeTeste.Processo());
        EtapaProcessoInput entrada = new("Prova oral", CaraterEtapa.Classificatoria.Codigo(), TipoDaProva, 1, CondicaoDoPublico: null, 1m, null, Produtos: [], Bancas: bancas, Recursos: []);

        return await declaracao.DeclararAsync(etapa, entrada, CancellationToken.None);
    }

    private static EtapaProcesso NovaEtapa() => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Prova oral", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(TipoDaProva, "PROVA_ORAL", "Prova oral", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: null),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;

    [Fact(DisplayName = "Os itens da banca da etapa ficam na ordem declarada")]
    public async Task Itens_NaOrdemDeclarada()
    {
        EtapaProcesso etapa = NovaEtapa();

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await DeclararAsync(etapa, Banca(null, Item("b"), Item("a")));

        resultado.IsSuccess.Should().BeTrue();
        ConferenciaDaBancaDeclarada conferencia = resultado.Value!.Single().Conferencia;
        conferencia.Itens.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("b", 1), ("a", 2));
    }

    [Fact(DisplayName = "Chave repetida é recusada sob o caminho da banca da etapa, e a etapa não muda")]
    public async Task Recusas_AcumulamSemAlterarAEtapa()
    {
        EtapaProcesso etapa = NovaEtapa();

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await DeclararAsync(etapa, Banca(null, Item("a"), Item("a")));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("bancas[0].itensDeConferencia[1].chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida));
        etapa.Bancas.Should().BeEmpty();
    }
}
