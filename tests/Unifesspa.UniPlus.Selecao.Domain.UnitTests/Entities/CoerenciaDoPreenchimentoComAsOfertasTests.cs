namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;
using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CoerenciaDoPreenchimentoComAsOfertasTests
{
    private static ItensAceitosDoPreenchimento Preenchimento(string?[] ordem, (string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)[] linhas)
    {
        PreenchimentoDeclarado declarado = new(null, null, null, ordem,
            linhas.Select(linha => new LinhaDeclarada(linha.ModalidadeCodigo, linha.Destinos)).ToList());
        return PreenchimentoDasVagas.ConferirForma(declarado).Itens;
    }

    private static ConfiguracaoDistribuicaoVagas Oferta() => ApoioDasModalidadesOfertadas.Oferta(
        [ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.AcaoAfirmativa("PCD", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);

    [Fact]
    public void Planejar_ItemInvalido_NaoRecusaComoNaoOfertado()
    {
        PreenchimentoDeclarado declarado = new(null, null, null, ["!", "AC", "PCD"],
            [new LinhaDeclarada("AC", null), new LinhaDeclarada("PCD", ["AC"])]);
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido);
        resultado.Errors.Select(erro => erro.Error.Code).Should().NotContain(PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
    }

    [Fact]
    public void Planejar_ConjuntoAberto_PreservaOrdemDeclarada()
    {
        PreenchimentoDeclarado declarado = new(new RegraCitada(RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 4)),
            new RegraCitada(RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 4)), null, ["PCD", "AC"],
            [new LinhaDeclarada("PCD", ["AC"]), new LinhaDeclarada("AC", null)]);
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo).Should().Equal("PCD", "AC");
        resultado.Value.Linhas.Select(item => item.ModalidadeCodigo).Should().Equal("PCD", "AC");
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
    private static ModalidadeSelecionada Cruzada(string codigo, string par, string? fallback) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = RegraRemanejamentoModalidade.Cruzado, RemanejamentoPar = par, RemanejamentoFallback = fallback, BaseLegal = "base legal" }, 10).Value!;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conferir_LinhaCruzada_ExigeParEDestinoFinalQuandoExiste(bool fallback, bool diferente)
    {
        ConfiguracaoDistribuicaoVagas oferta = ApoioDasModalidadesOfertadas.Oferta([ApoioDasModalidadesOfertadas.Ampla(), Cruzada("IND", "QUIL", fallback ? "AC" : null), Cruzada("QUIL", "IND", null)], OfertaCursoDeTeste.Medicina);
        string?[] destinos = diferente ? (fallback ? ["QUIL"] : ["QUIL", "AC"]) : (fallback ? ["QUIL", "AC"] : ["QUIL"]);
        IReadOnlyList<FieldError> erros = CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(["AC", "IND", "QUIL"], [("AC", null), ("IND", destinos), ("QUIL", new string?[] { "IND" })]), [oferta], true);
        erros.Select(e => e.Error.Code).Should().Equal(diferente ? [PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade] : Array.Empty<string>());
    }
    private static ConfiguracaoDistribuicaoVagas OfertaFederal(ModalidadeSelecionada[] modalidades) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 10 * modalidades.Length, PercentualDaReservaLegal = 0.5m,
            ReferenciaDemografica = DistribuicaoDeVagasDeTeste.Demografica(), RegraDeAjuste = DistribuicaoDeVagasDeTeste.Regra("AJUSTE_VAGAS_ARTIGO_11_PARAGRAFO_UNICO"),
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Lei12711.Codigo(), "v1", new string('a', 64)), Modalidades = modalidades,
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ModalidadeSelecionada ModalidadeDoConjunto(string codigo) => codigo switch
    {
        "AC" => ApoioDasModalidadesOfertadas.Ampla(),
        "AC_I" => Cruzada("AC_I", "AC_Q", null),
        "AC_Q" => Cruzada("AC_Q", "AC_I", null),
        "AC_PCD" => ApoioDasModalidadesOfertadas.AcaoAfirmativa(codigo, PredicadoDnf.SemClausula),
        _ => ApoioDasModalidadesOfertadas.CotaDaLei(codigo, PredicadoDnf.SemClausula),
    };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Conferir_ConjuntoFechadoDoCatalogo_NaoRecusa(int indice)
    {
        RegraCatalogoSeedItem regra = RegraCatalogoSeed.Itens.Where(i => i.Tipo == TipoRegra.RegraQuadroRemanejamento && i.DeclaracaoDaRegraJson.Contains('[')).ElementAt(indice);
        using JsonDocument documento = JsonDocument.Parse(regra.DeclaracaoDaRegraJson);
        JsonElement[] itens = documento.RootElement.GetProperty("quadro_de_remanejamento").EnumerateArray().ToArray();
        string?[] ordem = [.. itens.Select(i => i.GetProperty("modalidade").GetString())];
        (string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)[] linhas = [.. itens.Select(i => (i.GetProperty("modalidade").GetString(), i.TryGetProperty("destinos", out JsonElement destinos) ? (IReadOnlyList<string?>)destinos.EnumerateArray().Select(d => d.GetString()).ToArray() : null))];
        ModalidadesConferir(ordem, linhas, indice);
    }

    private static void ModalidadesConferir(string?[] ordem, (string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)[] linhas, int indice)
    {
        ModalidadeSelecionada[] modalidades = [.. ordem.Select(c => indice < 2 && c == "AC" ? DistribuicaoDeVagasDeTeste.AmplaConcorrencia() : indice < 2 && c != "AC_PCD" ? DistribuicaoDeVagasDeTeste.Federal(c!) : ModalidadeDoConjunto(c!))];
        ConfiguracaoDistribuicaoVagas oferta = indice < 2 ? OfertaFederal(modalidades) : ApoioDasModalidadesOfertadas.Oferta(modalidades, OfertaCursoDeTeste.Medicina);
        CoerenciaDoPreenchimentoComAsOfertas.Conferir(Preenchimento(ordem, linhas), [oferta], false).Should().BeEmpty();
        PlanejarConjuntoFechado(ordem, linhas, indice, oferta);
    }

    private static void PlanejarConjuntoFechado(string?[] ordem, (string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)[] linhas,
        int indice, ConfiguracaoDistribuicaoVagas oferta)
    {
        PreenchimentoDeclarado declarado = new(new RegraCitada(RegraDaSemente(TipoRegra.RegraOcupacaoVagas, indice)),
            new RegraCitada(RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, indice)), null, ordem,
            linhas.Select(linha => new LinhaDeclarada(linha.ModalidadeCodigo, linha.Destinos)).ToList());
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar([oferta], declarado);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo).Should().Equal(ordem);
        resultado.Value.Linhas.Select(item => item.ModalidadeCodigo).Should().Equal(linhas.Select(item => item.ModalidadeCodigo));
    }

    private static RegraCatalogo RegraDaSemente(TipoRegra tipo, int indice)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Where(regra => regra.Tipo == tipo).ElementAt(indice);
        return RegraCatalogo.Criar(item.Codigo, item.Versao, item.Tipo, JsonSerializer.Deserialize<JsonElement>(item.DeclaracaoDaRegraJson),
            JsonSerializer.Deserialize<JsonElement>(item.InvariantesJson), item.BaseLegal);
    }
}
