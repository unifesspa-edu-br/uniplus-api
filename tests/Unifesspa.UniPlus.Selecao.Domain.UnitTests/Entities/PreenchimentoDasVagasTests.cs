namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PreenchimentoDasVagasTests
{
    private static ReferenciaRegra Regra() => ReferenciaRegra.De("REGRA", "v1", new string('a', 64));

    private static Result<PreenchimentoDasVagas> Criar(ReferenciaRegra? ocupacao, ReferenciaRegra? quadro,
        ReferenciaRegra? momento, IReadOnlyList<string?>? ordem,
        IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)>? linhas)
    {
        PreenchimentoDeclarado declarado = new(ocupacao is null ? null : new RegraCitada(null),
            quadro is null ? null : new RegraCitada(null), null, ordem,
            linhas?.Select(linha => new LinhaDeclarada(linha.ModalidadeCodigo, linha.Destinos)).ToList());
        FormaDoPreenchimento forma = PreenchimentoDasVagas.ConferirForma(declarado);
        return forma.Recusas.Count > 0 ? Result<PreenchimentoDasVagas>.ValidationFailure(forma.Recusas)
            : Result<PreenchimentoDasVagas>.Success(PreenchimentoDasVagas.Criar(ocupacao!, quadro!, momento, forma.Itens));
    }

    [Fact]
    public void Criar_DadosValidos_MantemOrdemEDestinos()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["AC", "AC_PCD"],
            [("AC", null), ("AC_PCD", new string?[] { "AC", "OUTRA" })]);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.RegraDoMomento.Should().BeNull();
        resultado.Value.OrdemDeOcupacao.Select(item => (item.Posicao, item.ModalidadeCodigo)).Should().Equal((1, "AC"), (2, "AC_PCD"));
        resultado.Value.Linhas.Select(linha => (linha.Posicao, linha.ModalidadeCodigo)).Should().Equal((1, "AC"), (2, "AC_PCD"));
        resultado.Value.Linhas[0].Destinos.Should().BeEmpty();
        resultado.Value.Linhas[1].Destinos.Select(destino => (destino.Ordem, destino.ModalidadeCodigo)).Should().Equal((1, "AC"), (2, "OUTRA"));
    }

    [Fact]
    public void Criar_ListasAusentes_RecusaTodosOsObrigatorios()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(null, null, null, null, null);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria,
            PreenchimentoDasVagasErrorCodes.RegraDoQuadroObrigatoria,
            PreenchimentoDasVagasErrorCodes.OrdemDeOcupacaoObrigatoria,
            PreenchimentoDasVagasErrorCodes.QuadroDeRemanejamentoObrigatorio);
        resultado.Errors.Select(erro => erro.Field).Should().Equal("regraDeOcupacao", "regraDoQuadroDeRemanejamento", "ordemDeOcupacao", "quadroDeRemanejamento");
    }

    [Fact]
    public void Criar_DestinosAusentesEVazios_AceitaAmbos()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["AC", "AC_PCD"], [("AC", null), ("AC_PCD", Array.Empty<string?>())]);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Linhas.Select(linha => linha.Destinos.Count).Should().Equal(0, 0);
    }

    [Fact]
    public void Criar_CodigosInvalidosERepetidos_AcumulaRecusas()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(null, null, null, ["invalido", "AC", "AC"],
            [("AC", new string?[] { "invalido", "AC", "AC" }), ("AC", null), ("invalido", null)]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria, PreenchimentoDasVagasErrorCodes.RegraDoQuadroObrigatoria,
            PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, PreenchimentoDasVagasErrorCodes.ModalidadeRepetidaNaOrdem,
            PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, PreenchimentoDasVagasErrorCodes.DestinoIgualAModalidade,
            PreenchimentoDasVagasErrorCodes.DestinoRepetido, PreenchimentoDasVagasErrorCodes.DestinoIgualAModalidade,
            PreenchimentoDasVagasErrorCodes.LinhaRepetida, PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido);
        resultado.Errors.Select(erro => erro.Field).Should().Equal("regraDeOcupacao", "regraDoQuadroDeRemanejamento", "ordemDeOcupacao[0]", "ordemDeOcupacao[2]", "quadroDeRemanejamento[0].destinos[0]", "quadroDeRemanejamento[0].destinos[1]", "quadroDeRemanejamento[0].destinos[2]", "quadroDeRemanejamento[0].destinos[2]", "quadroDeRemanejamento[1].modalidadeCodigo", "quadroDeRemanejamento[2].modalidadeCodigo");
    }
    [Fact]
    public void Criar_RegraDeOcupacaoAusente_RecusaRegra()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(null, Regra(), null, ["AC"], [("AC", null)]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria);
    }

    [Fact]
    public void Criar_RegraDoQuadroAusente_RecusaRegra()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), null, null, ["AC"], [("AC", null)]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraDoQuadroObrigatoria);
    }

    [Fact]
    public void Criar_OrdemVazia_RecusaOrdem()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, [], [("AC", null)]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.OrdemDeOcupacaoObrigatoria);
    }

    [Fact]
    public void Criar_QuadroVazio_RecusaQuadro()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["AC"], []);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.QuadroDeRemanejamentoObrigatorio);
    }

    [Fact]
    public void Criar_ModalidadeRepetidaNaOrdem_RecusaSegundaPosicao()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["AC", "AC"], [("AC", null)]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.ModalidadeRepetidaNaOrdem);
        resultado.Errors[0].Field.Should().Be("ordemDeOcupacao[1]");
    }

    [Fact]
    public void Criar_LinhaRepetida_RecusaSegundaLinha()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["AC"], [("AC", null), ("AC", null)]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.LinhaRepetida);
        resultado.Errors[0].Field.Should().Be("quadroDeRemanejamento[1].modalidadeCodigo");
    }

    [Fact]
    public void Criar_DestinoRepetido_RecusaSegundaOcorrencia()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["AC"], [("AC", new string?[] { "OUTRA", "OUTRA" })]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.DestinoRepetido);
        resultado.Errors[0].Field.Should().Be("quadroDeRemanejamento[0].destinos[1]");
    }

    [Fact]
    public void Criar_DestinoIgualAModalidade_RecusaDestino()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["AC"], [("AC", new string?[] { "AC" })]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.DestinoIgualAModalidade);
        resultado.Errors[0].Field.Should().Be("quadroDeRemanejamento[0].destinos[0]");
    }

    [Theory]
    [InlineData("AC-PCD")]
    [InlineData("AÇÃO")]
    [InlineData("AC PCD")]
    [InlineData("ac")]
    [InlineData("   ")]
    public void Criar_FormatoDoCodigoInvalido_RecusaTodasAsPosicoes(string codigo)
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, [codigo], [(codigo, new string?[] { codigo })]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(Enumerable.Repeat(PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, 3));
        resultado.Errors.Select(erro => erro.Field).Should().Equal("ordemDeOcupacao[0]", "quadroDeRemanejamento[0].modalidadeCodigo", "quadroDeRemanejamento[0].destinos[0]");
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void Criar_ComprimentoDoCodigo_AplicaLimiteEmTodasAsPosicoes(int comprimento, bool valido)
    {
        string codigo = new('A', comprimento);
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, [codigo], [(codigo, new string?[] { codigo + "B" })]);
        resultado.Errors.Select(erro => erro.Field).Should().Equal(valido ? new[] { "quadroDeRemanejamento[0].destinos[0]" } : new[] { "ordemDeOcupacao[0]", "quadroDeRemanejamento[0].modalidadeCodigo", "quadroDeRemanejamento[0].destinos[0]" });
    }

    [Fact]
    public void Criar_CodigosInvalidosRepetidos_NaoAcumulaRecusasDependentes()
    {
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, ["invalido", "invalido"],
            [("invalido", new string?[] { "invalido", "invalido", "AC", "AC" }), ("invalido", null)]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido,
            PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido,
            PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, PreenchimentoDasVagasErrorCodes.DestinoRepetido,
            PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido);
    }

    [Fact]
    public void Criar_CodigoComSessentaCaracteres_AceitaEmTodasAsPosicoes()
    {
        string codigo = new('A', 60);
        Result<PreenchimentoDasVagas> resultado = Criar(Regra(), Regra(), null, [codigo], [("AC", new string?[] { codigo }), (codigo, null)]);
        resultado.IsSuccess.Should().BeTrue();
    }
    [Fact]
    public void ConferirForma_ItensRecusados_PreservaIndicesEIndicaListasIncompletas()
    {
        PreenchimentoDeclarado declarado = new(new RegraCitada(null), new RegraCitada(null), null,
            ["invalido", "AC"], [new LinhaDeclarada("invalido", null), new LinhaDeclarada("AC", ["invalido", "OUTRA"])]);
        FormaDoPreenchimento forma = PreenchimentoDasVagas.ConferirForma(declarado);
        forma.Itens.Ordem.Should().Equal(new ItemAceito(1, "AC"));
        forma.Itens.OrdemCompleta.Should().BeFalse();
        forma.Itens.QuadroCompleto.Should().BeFalse();
        forma.Itens.Linhas.Should().ContainSingle();
        forma.Itens.Linhas[0].Indice.Should().Be(1);
        forma.Itens.Linhas[0].Completa.Should().BeFalse();
        forma.Itens.Linhas[0].Destinos.Should().Equal(new ItemAceito(1, "OUTRA"));
    }

    [Fact]
    public void ConferirForma_RegrasCitadasSemCorrespondencia_NaoExigeRegras()
    {
        PreenchimentoDeclarado declarado = new(new RegraCitada(null), new RegraCitada(null), null,
            ["AC"], [new LinhaDeclarada("AC", null)]);
        PreenchimentoDasVagas.ConferirForma(declarado).Recusas.Should().BeEmpty();
    }

    [Fact]
    public void ItensAceitos_EntidadeGravada_UsaIndicesDasPosicoesEListasCompletas()
    {
        PreenchimentoDasVagas preenchimento = Criar(Regra(), Regra(), null, ["AC", "OUTRA"],
            [("AC", new string?[] { "OUTRA" })]).Value!;
        ItensAceitosDoPreenchimento itens = preenchimento.ItensAceitos();
        itens.Ordem.Should().Equal(new ItemAceito(0, "AC"), new ItemAceito(1, "OUTRA"));
        itens.OrdemCompleta.Should().BeTrue();
        itens.QuadroCompleto.Should().BeTrue();
        itens.Linhas[0].Indice.Should().Be(0);
        itens.Linhas[0].Completa.Should().BeTrue();
        itens.Linhas[0].Destinos.Should().Equal(new ItemAceito(0, "OUTRA"));
    }
}
