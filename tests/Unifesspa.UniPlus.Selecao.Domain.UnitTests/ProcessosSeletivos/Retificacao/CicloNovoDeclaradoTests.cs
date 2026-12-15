namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao.FaseDaRetificacaoDeTeste;

/// <summary>A forma de cada ciclo novo do pedido e a resolução dele, pela chave do lugar, contra a versão publicada.</summary>
public sealed class CicloNovoDeclaradoTests
{
    private const string Materia = "RESULTADO_PROVA";

    [Fact(DisplayName = "Item com a chave da fase, o tipo de ato e o papel é aceito")]
    public void ItemDaFase_EAceito()
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(3, "prova", null, Materia, PapelDaPublicacaoPrevista.Preliminar);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Posicao.Should().Be(3);
        resultado.Value.AtoCodigo.Should().Be(Materia);
        resultado.Value.Papel.Should().Be(PapelDaPublicacaoPrevista.Preliminar);
    }

    [Fact(DisplayName = "Item com a chave da etapa é aceito")]
    public void ItemDaEtapa_EAceito() =>
        CicloNovoDeclarado.Criar(0, null, "prova_objetiva", Materia, PapelDaPublicacaoPrevista.Preliminar).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "O papel definitivo passa na forma: quem o recusa é a conferência")]
    public void PapelDefinitivo_PassaNaForma() =>
        CicloNovoDeclarado.Criar(0, "prova", null, Materia, PapelDaPublicacaoPrevista.Definitivo).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Item sem chave de lugar é recusado no item do pedido")]
    public void SemLugar_ERecusado()
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(2, null, null, Materia, PapelDaPublicacaoPrevista.Preliminar);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[2]");
        recusa.Error.Code.Should().Be(CodigosDeValidacao.Regra);
    }

    [Fact(DisplayName = "Item com as duas chaves de lugar é recusado no item do pedido")]
    public void LugarDuplo_ERecusado()
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(1, "prova", "prova_objetiva", Materia, PapelDaPublicacaoPrevista.Preliminar);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[1]");
        recusa.Error.Code.Should().Be(CodigosDeValidacao.Regra);
    }

    [Theory(DisplayName = "Chave da fase fora do formato é recusada no campo da chave da fase")]
    [InlineData("Prova")]
    [InlineData("prova final")]
    [InlineData("1prova")]
    [InlineData("")]
    public void ChaveDaFaseInvalida_ERecusada(string chave)
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(4, chave, null, Materia, PapelDaPublicacaoPrevista.Preliminar);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[4].faseChave");
        recusa.Error.Code.Should().Be(ChaveLocal.CodigoDeErro);
    }

    [Fact(DisplayName = "Chave da etapa acima de 64 caracteres é recusada no campo da chave da etapa")]
    public void ChaveDaEtapaLonga_ERecusada()
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(0, null, new string('a', 65), Materia, PapelDaPublicacaoPrevista.Preliminar);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[0].etapaChave");
        recusa.Error.Code.Should().Be(ChaveLocal.CodigoDeErro);
    }

    [Theory(DisplayName = "Código do tipo de ato vazio ou acima de 60 caracteres é recusado no campo do código")]
    [InlineData(null)]
    [InlineData("")]
    public void AtoCodigoAusente_ERecusado(string? atoCodigo) => ConferirRecusaDoAto(atoCodigo);

    [Fact(DisplayName = "Código do tipo de ato com 61 caracteres é recusado e com 60 é aceito")]
    public void AtoCodigoLongo_ERecusadoNoLimite()
    {
        ConferirRecusaDoAto(new string('A', 61));
        CicloNovoDeclarado.Criar(0, "prova", null, new string('A', 60), PapelDaPublicacaoPrevista.Preliminar).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Item sem papel é recusado no campo do papel")]
    public void SemPapel_ERecusado()
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(5, "prova", null, Materia, null);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[5].papel");
        recusa.Error.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
    }

    [Fact(DisplayName = "As recusas de forma do item se acumulam: o lugar, o tipo de ato e o papel")]
    public void RecusasDeFormaDoItem_Acumulam()
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(0, null, null, null, null);

        resultado.Errors.Select(static e => e.Field).Should().Equal("ciclosNovos[0]", "ciclosNovos[0].atoCodigo", "ciclosNovos[0].papel");
        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(CodigosDeValidacao.Regra, CodigosDeValidacao.Tamanho, CodigosDeValidacao.Obrigatorio);
    }

    [Fact(DisplayName = "Resolve a fase pela chave e o produto pelo tipo de ato e papel, na identidade do item do edital")]
    public void ItemDaFase_ResolvePelaChave()
    {
        ProdutoDaFase preliminar = Preliminar(Materia);
        FaseCronograma prova = Fase(2, "PROVA", produtos: [preliminar, Definitivo(Materia)]);
        FaseCronograma outra = Fase(3, "RESULTADO", produtos: [Preliminar(Materia)]);

        IdentidadeDoItemDoEdital? item = CicloDaFase(0, prova, preliminar).ItemNaVersao([outra, prova], []);

        item.Should().Be(Item(prova, preliminar));
    }

    [Fact(DisplayName = "Resolve a etapa pela chave e o produto pelo tipo de ato e papel, na identidade do item do edital")]
    public void ItemDaEtapa_ResolvePelaChave()
    {
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Prova objetiva", 1m, "PROVA", ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar));
        ProdutoDaEtapa produto = etapa.Produtos.Single();

        IdentidadeDoItemDoEdital? item = CicloDaEtapa(0, etapa, produto).ItemNaVersao([Fase(1, "PROVA")], [etapa]);

        item.Should().Be(IdentidadeDoItemDoEdital.DaEtapa(etapa, produto));
    }

    [Fact(DisplayName = "Chave que não existe na versão publicada não resolve")]
    public void ChaveInexistente_NaoResolve()
    {
        ProdutoDaFase preliminar = Preliminar(Materia);
        FaseCronograma prova = Fase(2, "PROVA", produtos: [preliminar]);
        CicloNovoDeclarado daFaseAusente = CicloNovoDeclarado.Criar(0, "outra", null, Materia, PapelDaPublicacaoPrevista.Preliminar).Value!;
        CicloNovoDeclarado daEtapaAusente = CicloNovoDeclarado.Criar(1, null, "prova", Materia, PapelDaPublicacaoPrevista.Preliminar).Value!;

        daFaseAusente.ItemNaVersao([prova], []).Should().BeNull();
        daEtapaAusente.ItemNaVersao([prova], []).Should().BeNull("a chave da etapa não procura entre as fases");
    }

    [Fact(DisplayName = "Tipo de ato ou papel que o lugar não tem não resolve")]
    public void ProdutoInexistente_NaoResolve()
    {
        FaseCronograma prova = Fase(2, "PROVA", produtos: [Preliminar(Materia)]);

        CicloNovoDeclarado.Criar(0, "prova", null, "RESULTADO_ANALISE", PapelDaPublicacaoPrevista.Preliminar).Value!
            .ItemNaVersao([prova], []).Should().BeNull();
        CicloNovoDeclarado.Criar(0, "prova", null, Materia, PapelDaPublicacaoPrevista.Definitivo).Value!
            .ItemNaVersao([prova], []).Should().BeNull();
    }

    private static void ConferirRecusaDoAto(string? atoCodigo)
    {
        Result<CicloNovoDeclarado> resultado = CicloNovoDeclarado.Criar(0, "prova", null, atoCodigo, PapelDaPublicacaoPrevista.Preliminar);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[0].atoCodigo");
        recusa.Error.Code.Should().Be(CodigosDeValidacao.Tamanho);
    }
}
