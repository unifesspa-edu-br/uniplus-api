namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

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

public sealed class RegrasDoPreenchimentoDasVagasTests
{
    private static PreenchimentoDeclarado DeclaradoComRecusasIniciais() =>
        RegrasDoPreenchimentoDeTeste.DaSemente(3, ["!", "AC"], [new LinhaDeclarada("AC", ["COTA"])]) with { Ocupacao = new RegraCitada(null), Momento = new RegraCitada(null) };

    [Fact]
    public void Planejar_RecusasCompativeis_AcumulaCodigosECamposNaOrdem()
    {
        ConfiguracaoDistribuicaoVagas oferta = ApoioDasModalidadesOfertadas.Oferta([ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.CotaDaLei("COTA", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);
        PreenchimentoDeclarado declarado = DeclaradoComRecusasIniciais();
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([oferta], declarado);
        resultado.Errors.Select(erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, "ordemDeOcupacao[0]"),
            (PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, "regraDeOcupacao"),
            (PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, "regraDoMomentoDoRemanejamento"),
            (PreenchimentoDasVagasErrorCodes.LinhaDivergeDaRegra, "quadroDeRemanejamento[0].destinos"),
            (PreenchimentoDasVagasErrorCodes.LinhaDivergeDaRegra, "quadroDeRemanejamento"), (PreenchimentoDasVagasErrorCodes.LinhaDivergeDaRegra, "quadroDeRemanejamento"),
            (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, "ordemDeOcupacao"),
            (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, "quadroDeRemanejamento"),
            (CascataDeRemanejamentoErrorCodes.ForaDoRegimeFederal, "quadroDeRemanejamento"));
    }

    [Fact]
    public void Planejar_CodigoInvalidoNaPrimeiraPosicao_AindaConfereRegraEConjuntoAberto()
    {
        PreenchimentoDeclarado declarado = RegrasDoPreenchimentoDeTeste.DaSemente(4, ["!", "AC"], [new LinhaDeclarada("AC", null)]) with { Ocupacao = new RegraCitada(null) };
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([], declarado);
        resultado.Errors.Select(erro => erro.Error.Code).Should().ContainInOrder(PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta);
    }

    [Fact]
    public void Planejar_RegraNaoCitada_RecusaSomenteObrigatoriedadeDaRegra()
    {
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd() with { Ocupacao = null };
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        resultado.Errors.Select(erro => (erro.Error.Code, erro.Field)).Should().Equal((PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria, "regraDeOcupacao"));
    }

    [Fact]
    public void Planejar_ItemRecusadoNaForma_NaoConfereItemComoNaoOfertado()
    {
        PreenchimentoDeclarado declarado = RegrasDoPreenchimentoDeTeste.DaSemente(4, ["!", "AC", "PCD"], [new LinhaDeclarada("AC", null), new LinhaDeclarada("PCD", ["AC"])]);
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        resultado.Errors.Select(erro => (erro.Error.Code, erro.Field)).Should().Equal((PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, "ordemDeOcupacao[0]"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Planejar_ConjuntoFechadoCorreto_DevolveEntidadeNaOrdemDeclarada(int indice)
    {
        (string?[] ordem, LinhaDeclarada[] linhas, ConfiguracaoDistribuicaoVagas oferta) = ConjuntoFechado(indice);
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([oferta], RegrasDoPreenchimentoDeTeste.DaSemente(indice, ordem, linhas));
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo).Should().Equal(ordem);
        resultado.Value.Linhas.Select(item => item.ModalidadeCodigo).Should().Equal(linhas.Select(item => item.ModalidadeCodigo));
        resultado.Value.Linhas.Select(item => item.Destinos.Select(destino => destino.ModalidadeCodigo)).Should().Equal(linhas.Select(item => item.Destinos ?? []), (obtidos, esperados) => obtidos.SequenceEqual(esperados));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Planejar_ConjuntoAberto_DependeDeOfertaAberta(bool temOferta)
    {
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd(true);
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar(temOferta ? [Oferta()] : [], declarado);
        if (!temOferta) { resultado.Errors.Count(erro => erro.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta).Should().Be(2); return; }
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo).Should().Equal("PCD", "AC");
        resultado.Value.Linhas.Select(item => item.ModalidadeCodigo).Should().Equal("PCD", "AC");
        resultado.Value.Linhas[0].Destinos.Select(destino => destino.ModalidadeCodigo).Should().Equal("AC");
    }
    [Fact]
    public void Planejar_MomentoDeOutroTipo_Recusa()
    {
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd() with { Momento = new RegraCitada(RegraDoCatalogoCitada.De(RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 4))) };
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        resultado.Errors.Select(erro => (erro.Error.Code, erro.Field)).Should().Equal((PreenchimentoDasVagasErrorCodes.RegraDeTipoDiferente, "regraDoMomentoDoRemanejamento"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Planejar_MomentoOpcionalOuValido_MontaReferencia(bool citado)
    {
        RegraCatalogo momento = RegraCatalogo.Criar("MOMENTO", "v1", TipoRegra.RegraMomentoRemanejamento, JsonSerializer.Deserialize<JsonElement>("{}"), JsonSerializer.Deserialize<JsonElement>("[]"), "Base legal");
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd() with { Momento = citado ? new RegraCitada(RegraDoCatalogoCitada.De(momento)) : null };
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.RegraDoMomento.Should().Be(citado ? momento.Referencia() : null);
    }

    [Fact]
    public void ConferirSemAsOfertas_ComRecusasDasPrimeirasConferencias_PreservaOrdemECampos()
    {
        PreenchimentoDeclarado declarado = DeclaradoComRecusasIniciais();
        IReadOnlyList<FieldError> recusas = RegrasDoPreenchimentoDasVagas.ConferirSemAsOfertas(declarado);
        Result<PreenchimentoDasVagas> planejado = RegrasDoPreenchimentoDasVagas.Planejar([], declarado);
        recusas.Should().NotBeEmpty();
        planejado.Errors.Take(recusas.Count).Should().Equal(recusas);
    }

    [Fact]
    public void ConferirSemAsOfertas_ComRegraAbertaSemOferta_NaoRecusaPorOferta()
    {
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd(true);
        RegrasDoPreenchimentoDasVagas.ConferirSemAsOfertas(declarado).Should().BeEmpty();
        RegrasDoPreenchimentoDasVagas.Planejar([], declarado).Errors.Should().NotBeEmpty();
    }

    [Fact]
    public void De_RegraCatalogo_CopiaDadosCitados()
    {
        RegraCatalogo regra = RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 3);
        RegraDoCatalogoCitada citada = RegraDoCatalogoCitada.De(regra);
        citada.Tipo.Should().Be(regra.Tipo);
        citada.Referencia.Should().BeEquivalentTo(regra.Referencia());
        citada.DeclaracaoDaRegra.Should().Be(regra.DeclaracaoDaRegra);
    }

}
