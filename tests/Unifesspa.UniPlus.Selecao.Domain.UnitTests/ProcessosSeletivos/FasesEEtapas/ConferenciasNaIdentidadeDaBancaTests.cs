namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciasNaIdentidadeDaBancaTests
{
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("banca").Value;
    private static ItemDeConferencia Item(string chave) => ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value, "Texto", 1);
    private static ModalidadeDaConvocacaoCopiada Modalidade() => ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid());

    [Fact]
    public void DefinirEtapas_BancaDaFaseForaDoPedido_PreservaOrdemEPosicoes()
    {
        Cenario cenario = new();
        cenario.Definir([], null);
        IdentidadesDasBancasDeTeste.PrepararItensForaDeOrdem(cenario.Identidade);
        cenario.DefinirEtapa();
        cenario.Identidade.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Posicao))
            .Should().Equal(("a", 1), ("b", 2), ("c", 3));
    }

    [Fact]
    public void DefinirCronogramaFases_BancaDaEtapaForaDoPedido_PreservaOrdemEPosicoes()
    {
        Cenario cenario = new();
        cenario.Definir([], null);
        cenario.DefinirEtapa();
        IdentidadesDasBancasDeTeste.PrepararItensForaDeOrdem(cenario.IdentidadeDaEtapa);
        cenario.Definir([], null);
        cenario.IdentidadeDaEtapa.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Posicao))
            .Should().Equal(("a", 1), ("b", 2), ("c", 3));
    }

    [Fact]
    public void DefinirCronogramaFases_ReordenaItensDaBancaMantida_PreservaIdentificadoresELinhas()
    {
        Cenario cenario = new();
        cenario.Definir([Item("a"), Item("b")], [Modalidade()]);
        IdentidadeDaBanca identidade = cenario.Identidade;
        Guid primeiro = identidade.ItensDeConferencia.First().Id;
        Guid segundo = identidade.ItensDeConferencia.Last().Id;
        ModalidadeDaConvocacaoCopiada modalidade = identidade.ModalidadesDaConvocacao.Single();
        cenario.Definir([Item("b"), Item("a")], [Modalidade()]);
        cenario.Identidade.Should().BeSameAs(identidade);
        identidade.ItensDeConferencia.Select(static item => (item.Id, item.Posicao)).Should().Equal((segundo, 1), (primeiro, 2));
        identidade.ModalidadesDaConvocacao.Single().Should().BeSameAs(modalidade);
    }

    [Fact]
    public void DefinirCronogramaFases_RetiraEReincluiItem_GeraNovoIdentificador()
    {
        Cenario cenario = new();
        cenario.Definir([Item("a")], null);
        Guid anterior = cenario.Identidade.ItensDeConferencia.Single().Id;
        cenario.Definir([], null);
        cenario.Definir([Item("a")], null);
        cenario.Identidade.ItensDeConferencia.Single().Id.Should().NotBe(anterior);
    }

    [Fact]
    public void DefinirCronogramaFases_AlteraFiltroDeclarado_UsaValorRecebido()
    {
        Cenario cenario = new();
        cenario.Definir([], null);
        cenario.Identidade.FiltroDeModalidadesDeclarado.Should().BeFalse();
        cenario.Definir([], [Modalidade()]);
        cenario.Identidade.FiltroDeModalidadesDeclarado.Should().BeTrue();
        cenario.Definir([], null);
        cenario.Identidade.FiltroDeModalidadesDeclarado.Should().BeFalse();
    }

    [Fact]
    public void DefinirCronogramaFases_SemFiltroDeModalidades_CompetenciaIndeterminada()
    {
        Cenario cenario = new();
        cenario.Definir([], [Modalidade()]);
        cenario.Definir([], null);
        cenario.Identidade.Filtro.Atende("AC").Should().BeFalse();
        cenario.Identidade.Filtro.Atende("PCD").Should().BeFalse();
    }

    [Fact]
    public void DefinirEtapas_RecebeConferencia_MantemListasDaFaseForaDoPedido()
    {
        Cenario cenario = new();
        cenario.Definir([Item("fase_item")], [Modalidade()]);
        IdentidadeDaBanca identidade = cenario.Identidade;
        Guid item = identidade.ItensDeConferencia.Single().Id;
        cenario.DefinirEtapa();
        identidade.ItensDeConferencia.Single().Id.Should().Be(item);
        identidade.ModalidadesDaConvocacao.Single().Codigo.Should().Be("AC");
        cenario.IdentidadeDaEtapa.ItensDeConferencia.Single().Chave.Should().Be(ChaveLocal.Criar("etapa_item").Value);
        cenario.IdentidadeDaEtapa.FiltroDeModalidadesDeclarado.Should().BeTrue();
    }

    [Fact]
    public void Planejar_ChaveRepetidaEmOutroLugar_PreservaIdentidadeForaDoPedido()
    {
        BancaRequerida bancaDaFase = BancaRequerida.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        BancaDaEtapa bancaDaEtapa = BancaDaEtapa.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental));
        FaseCronograma fase = new ModeloDeFase("INSCRICAO", 1) { Bancas = [bancaDaFase] }.Criar();
        EtapaProcesso etapa = new ModeloDeEtapa("Prova") { Bancas = [bancaDaEtapa] }.Criar();
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(bancaDaEtapa);
        identidade.ConciliarDeclaracao(new(Chave, null, [Item("original")]));
        Guid anterior = identidade.ItensDeConferencia.Single().Id;
        PlanoDasIdentidadesDasBancas.Planejar([identidade], [fase], [etapa], new([new(Chave, null, [Item("novo")])]), LugarDaBanca.Fase);
        identidade.ItensDeConferencia.Single().Id.Should().Be(anterior);
    }

    private sealed class Cenario
    {
        private readonly ModeloDeFase _modelo = new("INSCRICAO", 1);
        private readonly ProcessoSeletivo _processo = ProcessoSeletivo.Criar(
            "PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

        internal IdentidadeDaBanca Identidade => _processo.IdentidadesDasBancas.Single(banca => banca.Chave == Chave);

        internal IdentidadeDaBanca IdentidadeDaEtapa => _processo.IdentidadesDasBancas.Single(banca => banca.Chave != Chave);

        internal void Definir(IReadOnlyList<ItemDeConferencia> itens, IReadOnlyList<ModalidadeDaConvocacaoCopiada>? modalidades)
        {
            Guid? anterior = _processo.IdentidadesDasBancas.SingleOrDefault(banca => banca.Chave == Chave)?.Id;
            BancaRequerida banca = BancaRequerida.Criar(Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), [],
                idDaBancaQueSubstitui: anterior);
            FaseCronograma fase = (_modelo with { Bancas = [banca] }).Criar();
            Result resultado = _processo.DefinirCronogramaFases([fase], [], new([new(Chave, modalidades, itens)]));
            resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static erro => erro.Error.Code)));
        }
        internal void DefinirEtapa()
        {
            ChaveLocal chave = ChaveLocal.Criar("etapa_banca").Value;
            BancaDaEtapa banca = BancaDaEtapa.Criar(chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental));
            EtapaProcesso etapa = new ModeloDeEtapa("Prova") { Bancas = [banca] }.Criar();
            Result resultado = _processo.DefinirEtapas([etapa], new([new(chave, [Modalidade()], [Item("etapa_item")])]));
            resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static erro => erro.Error.Code)));
        }
    }
}
