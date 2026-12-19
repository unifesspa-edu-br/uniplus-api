namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoPreenchimentoDasVagas;

public sealed class CoerenciaDoPreenchimentoComAsOfertasTests
{
    [Fact]
    public void Planejar_ItemInvalido_NaoRecusaComoNaoOfertado()
    {
        PreenchimentoDeclarado declarado = new(null, null, null, ["!", "AC", "PCD"],
            [new LinhaDeclarada("AC", null), new LinhaDeclarada("PCD", ["AC"])]);
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido);
        resultado.Errors.Select(erro => erro.Error.Code).Should().NotContain(PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
    }

    private static ItensAceitosDoPreenchimento Preenchimento(string?[] ordem, (string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)[] linhas)
    {
        PreenchimentoDeclarado declarado = new(null, null, null, ordem,
            linhas.Select(linha => new LinhaDeclarada(linha.ModalidadeCodigo, linha.Destinos)).ToList());
        return PreenchimentoDasVagas.ConferirForma(declarado).Itens;
    }

    [Fact]
    public void Conferir_OfertaCoerente_NaoRecusa() =>
        CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD"], [("AC", null), ("PCD", new string?[] { "AC" })]), [Oferta()], true).Should().BeEmpty();

    [Fact]
    public void Conferir_AusenciasENaoOfertadas_AcumulaRecusas()
    {
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(
            Preenchimento(["AC", "OUTRA"], [("AC", new string?[] { "OUTRA" }), ("OUTRA", null)]), [Oferta()], true);
        erros.Select(e => e.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao,
            PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada,
            PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto, PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
    }

    [Fact]
    public void Conferir_LinhaAbertaDiferente_Recusa() =>
        CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD"], [("AC", new string?[] { "PCD" }), ("PCD", null)]), [Oferta()], true)
            .Select(e => e.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade, PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade);
    [Fact]
    public void Conferir_CotaForaDoRegime_RecusaRegime()
    {
        ConfiguracaoDistribuicaoVagas oferta = ApoioDasModalidadesOfertadas.Oferta(
            [ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.CotaDaLei("COTA", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(
            Preenchimento(["AC", "COTA"], [("AC", null), ("COTA", null)]), [oferta], true);
        erros.Select(e => e.Error.Code).Should().Equal(CascataDeRemanejamentoErrorCodes.ForaDoRegimeFederal);
    }

    [Fact]
    public void Conferir_OfertasEmOrdemInversa_OrdenaAusenciasPorCodigo()
    {
        ConfiguracaoDistribuicaoVagas oferta = ApoioDasModalidadesOfertadas.Oferta(
            [ApoioDasModalidadesOfertadas.AcaoAfirmativa("PCD", PredicadoDnf.SemClausula), ApoioDasModalidadesOfertadas.Ampla()], OfertaCursoDeTeste.Medicina);
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento([], []), [oferta], false);
        erros.Select(erro => erro.Error.Message).Should().SatisfyRespectively(
            mensagem => mensagem.Should().Contain("AC"), mensagem => mensagem.Should().Contain("AC"),
            mensagem => mensagem.Should().Contain("PCD"), mensagem => mensagem.Should().Contain("PCD"));
    }

    [Fact]
    public void Conferir_ModalidadesSemPosicao_RecusaUmaVezPorCodigo()
    {
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC"], [("AC", null), ("PCD", new string?[] { "AC" })]), [Oferta(), Oferta()], true);
        erros.Should().ContainSingle().Which.Error.Message.Should().Contain("PCD");
        erros[0].Error.Code.Should().Be(PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao);
    }

    [Fact]
    public void Conferir_ModalidadesSemLinha_RecusaUmaVezPorCodigo()
    {
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD"], [("AC", null)]), [Oferta(), Oferta()], true);
        erros.Should().ContainSingle().Which.Error.Message.Should().Contain("PCD");
        erros[0].Error.Code.Should().Be(PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_LinhaDeAmpla_DivergeSomenteComDestino(bool diferente)
    {
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD"], [("AC", diferente ? new string?[] { "PCD" } : null), ("PCD", new string?[] { "AC" })]), [Oferta()], true);
        erros.Select(e => e.Error.Code).Should().Equal(diferente ? [PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade] : Array.Empty<string>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_LinhaDeDestinoUnico_DivergeSomenteQuandoDiferente(bool diferente)
    {
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD"], [("AC", null), ("PCD", diferente ? null : new string?[] { "AC" })]), [Oferta()], true);
        erros.Select(e => e.Error.Code).Should().Equal(diferente ? [PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade] : Array.Empty<string>());
    }

    [Fact]
    public void Conferir_DestinoNaoOfertado_NaoRepeteRecusaDeCadastro()
    {
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD"], [("AC", null), ("PCD", new string?[] { "OUTRA" })]), [Oferta()], true);
        erros.Select(e => e.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto);
    }

    [Fact]
    public void Conferir_DestinoDesconhecido_RecusaDestinoForaDoConjunto()
    {
        ConfiguracaoDistribuicaoVagas oferta = Oferta();
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(
            Preenchimento(["AC", "PCD"], [("AC", null), ("PCD", new string?[] { "DESCONHECIDA" })]), [oferta], false);
        erros.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto, "quadroDeRemanejamento[1].destinos[0]"));
    }

    [Fact]
    public void Conferir_DestinoConhecidoForaDaOferta_RecusaDestinoForaDoConjunto()
    {
        ModalidadeSelecionada conhecida = ModalidadeDoConjunto("AC_PCD");
        ConfiguracaoDistribuicaoVagas oferta = Oferta();
        oferta.Modalidades.Select(static modalidade => modalidade.Codigo).Should().NotContain(conhecida.Codigo);
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(
            Preenchimento(["AC", "PCD"], [("AC", null), ("PCD", new string?[] { conhecida.Codigo })]), [oferta], false);
        erros.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto, "quadroDeRemanejamento[1].destinos[0]"));
    }

    [Fact]
    public void Conferir_LinhaNaoOfertada_NaoRepeteRecusaDeCadastro()
    {
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD"], [("AC", null), ("PCD", new string?[] { "AC" }), ("OUTRA", null)]), [Oferta()], true);
        erros.Select(e => e.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
    }

    [Fact]
    public void Conferir_RecusasDasTresConferencias_MantemCodigosECampos()
    {
        ConfiguracaoDistribuicaoVagas oferta = ApoioDasModalidadesOfertadas.Oferta([ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.AcaoAfirmativa("PCD", PredicadoDnf.SemClausula), ApoioDasModalidadesOfertadas.CotaDaLei("COTA", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "PCD", "COTA", "OUTRA"], [("AC", new string?[] { "PCD" }), ("PCD", new string?[] { "AC" }), ("COTA", new string?[] { "AC" }), ("OUTRA", null)]), [oferta], true);
        erros.Select(e => (e.Error.Code, e.Field)).Should().Equal((PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, "ordemDeOcupacao[3]"), (PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, "quadroDeRemanejamento[3].modalidadeCodigo"), (PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade, "quadroDeRemanejamento[0].destinos"), (CascataDeRemanejamentoErrorCodes.ForaDoRegimeFederal, "quadroDeRemanejamento"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conferir_LinhaCruzada_ExigeParEDestinoFinalQuandoExiste(bool destinoFinal, bool diferente)
    {
        ConfiguracaoDistribuicaoVagas oferta = ApoioDasModalidadesOfertadas.Oferta([ApoioDasModalidadesOfertadas.Ampla(), Cruzada("IND", "QUIL", destinoFinal ? "AC" : null), Cruzada("QUIL", "IND", null)], OfertaCursoDeTeste.Medicina);
        string?[] destinos = diferente ? (destinoFinal ? ["QUIL"] : ["QUIL", "AC"]) : (destinoFinal ? ["QUIL", "AC"] : ["QUIL"]);
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "IND", "QUIL"], [("AC", null), ("IND", destinos), ("QUIL", new string?[] { "IND" })]), [oferta], true);
        erros.Select(e => e.Error.Code).Should().Equal(diferente ? [PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade] : Array.Empty<string>());
    }

}
