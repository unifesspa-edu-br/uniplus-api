namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

public sealed class CabeRecursoNosProdutosPrevistosTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Fact]
    public async Task Consultar_PreliminarComRecurso_InformaQueCabeRecurso()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));

        (await _cenario.Recursos.ItemNaLista(preliminar.Id)).CabeRecurso.Should().BeTrue();
    }

    [Fact]
    public async Task Consultar_PreliminarSemRecurso_InformaQueNaoCabeRecurso()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();

        (await _cenario.Recursos.ItemNaLista(preliminar.Id)).CabeRecurso.Should().BeFalse();
    }

    [Fact]
    public async Task Consultar_Definitivo_InformaQueNaoCabeRecurso()
    {
        (_, ProdutoDaFase definitivo) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));

        (await _cenario.Recursos.ItemNaLista(definitivo.Id)).CabeRecurso.Should().BeFalse();
    }

    [Fact]
    public async Task Consultar_CalendarioSemCobertura_InformaRecursoSemPrazo()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(DataDoAto);

        ProdutoPrevistoDto produto = await _cenario.Recursos.ItemNaLista(preliminar.Id);

        produto.CabeRecurso.Should().BeTrue();
        produto.PrazoPrevistoDoRecurso.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_PreliminarPublicado_InformaQueCabeRecurso()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));
        _cenario.Publicado(Materia, preliminar.Id);

        (await _cenario.Recursos.ItemNaLista(preliminar.Id)).CabeRecurso.Should().BeTrue();
    }
}
