namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class CondicoesDoItemDaBancaTests
{
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("documento").Value;

    [Fact]
    public void Criar_CondicoesOmitidasOuVazias_DistingueOsEstados()
    {
        ItemDeConferencia omitidas = ItemDeConferencia.Criar(Chave, "Documento", 1);
        ItemDeConferencia vazias = ItemDeConferencia.Criar(Chave, "Documento", 1, PredicadoDnf.SemClausula);
        omitidas.CondicoesDeclaradas.Should().BeFalse();
        omitidas.Predicado.Should().BeNull();
        vazias.CondicoesDeclaradas.Should().BeTrue();
        vazias.Predicado!.Clausulas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Operador.Igual, "\"texto\"")]
    [InlineData(Operador.Igual, "123")]
    [InlineData(Operador.Igual, "true")]
    [InlineData(Operador.AlgumDe, "[]")]
    [InlineData(Operador.AlgumDe, "[\"um\"]")]
    [InlineData(Operador.AlgumDe, "[\"um\",\"dois\"]")]
    [InlineData(Operador.NenhumDe, "[]")]
    [InlineData(Operador.NenhumDe, "[\"um\"]")]
    [InlineData(Operador.NenhumDe, "[\"um\",\"dois\"]")]
    public void Criar_CondicaoDeclarada_PreservaPredicado(Operador operador, string json)
    {
        CondicaoDnf comparacao = CondicaoDnf.Criar("dado", operador, JsonDocument.Parse(json).RootElement).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(1, comparacao)]).Value!;
        ItemDeConferencia item = ItemDeConferencia.Criar(Chave, "Documento", 1, predicado);
        item.CondicoesDeclaradas.Should().BeTrue();
        item.Predicado!.MesmoConteudo(predicado).Should().BeTrue();
    }

    [Fact]
    public void Criar_AlternativaVazia_Recusa()
    {
        ClausulaDnf.Criar([]).IsFailure.Should().BeTrue();
    }
    [Fact]
    public void Conciliar_AlteracaoDeOperador_ReaproveitaItemEComparacao()
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.Criar(Guid.NewGuid(), Chave, LugarDaBanca.Fase);
        banca.ConciliarDeclaracao(new(Chave, null, [ItemCom(Operador.Igual, "\"um\"")]));
        ItemDeConferencia original = banca.ItensDeConferencia.Single();
        ComparacaoDoItemDeConferencia condicao = original.Condicoes.Single();
        banca.ConciliarDeclaracao(new(Chave, null, [ItemCom(Operador.AlgumDe, "[\"dois\"]")]));
        banca.ItensDeConferencia.Single().Should().BeSameAs(original);
        original.Condicoes.Single().Should().BeSameAs(condicao);
        condicao.Operador.Should().Be(Operador.AlgumDe);
        condicao.Valores.Single().Texto.Should().Be("dois");
        banca.ConciliarDeclaracao(new(Chave, null, [ItemDeConferencia.Criar(Chave, "Documento", 1)]));
        original.CondicoesDeclaradas.Should().BeFalse();
        original.Condicoes.Should().BeEmpty();
    }

    [Fact]
    public void Conciliar_ReordenacaoERetirada_ReaproveitaPosicoesExistentes()
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.Criar(Guid.NewGuid(), Chave, LugarDaBanca.Fase);
        banca.ConciliarDeclaracao(new(Chave, null, [ItemComComparacoes("um", "dois", "tres")]));
        ItemDeConferencia item = banca.ItensDeConferencia.Single();
        ComparacaoDoItemDeConferencia[] originais = [.. item.Condicoes.OrderBy(c => c.Posicao)];
        banca.ConciliarDeclaracao(new(Chave, null, [ItemComComparacoes("tres", "um")]));
        ComparacaoDoItemDeConferencia[] atuais = [.. item.Condicoes.OrderBy(c => c.Posicao)];
        atuais.Should().Equal(originais.Take(2));
        atuais.Select(c => c.ValorTexto).Should().Equal("tres", "um");
    }

    [Fact]
    public void Conciliar_ValoresDaLista_ReaproveitaPosicoesERetiraExcedentes()
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.Criar(Guid.NewGuid(), Chave, LugarDaBanca.Fase);
        banca.ConciliarDeclaracao(new(Chave, null, [ItemCom(Operador.AlgumDe, "[\"um\",\"dois\"]")]));
        ComparacaoDoItemDeConferencia condicao = banca.ItensDeConferencia.Single().Condicoes.Single();
        ValorDaCondicaoDoItem primeiro = condicao.Valores.OrderBy(v => v.Posicao).First();
        banca.ConciliarDeclaracao(new(Chave, null, [ItemCom(Operador.NenhumDe, "[\"outro\"]")]));
        condicao.Valores.Should().ContainSingle().Which.Should().BeSameAs(primeiro);
        primeiro.Texto.Should().Be("outro");
    }

    [Fact]
    public void Criar_MultiplasAlternativas_PreservaOrdem()
    {
        CondicaoDnf primeira = CondicaoDnf.Criar("a", Operador.Igual, JsonSerializer.SerializeToElement("um")).Value!;
        CondicaoDnf segunda = CondicaoDnf.Criar("b", Operador.Igual, JsonSerializer.SerializeToElement("dois")).Value!;
        CondicaoDnf terceira = CondicaoDnf.Criar("c", Operador.Igual, JsonSerializer.SerializeToElement(false)).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(1, primeira), (1, segunda), (2, terceira)]).Value!;
        ItemDeConferencia item = ItemDeConferencia.Criar(Chave, "Documento", 1, predicado);
        item.Predicado!.MesmoConteudo(predicado).Should().BeTrue();
    }

    private static ItemDeConferencia ItemComComparacoes(params string[] textos)
    {
        (int, CondicaoDnf)[] comparacoes = [.. textos.Select(texto =>
            (1, CondicaoDnf.Criar("dado", Operador.Igual, JsonSerializer.SerializeToElement(texto)).Value!))];
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(comparacoes).Value!;
        return ItemDeConferencia.Criar(Chave, "Documento", 1, predicado);
    }

    private static ItemDeConferencia ItemCom(Operador operador, string json)
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("dado", operador, JsonDocument.Parse(json).RootElement).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(1, condicao)]).Value!;
        return ItemDeConferencia.Criar(Chave, "Documento", 1, predicado);
    }
}
