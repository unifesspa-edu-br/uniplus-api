namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ProjecaoDasVagasTests
{
    [Theory(DisplayName = "O ramo do quadro fixado sai do código da regra congelada, qualquer que seja a versão que o catálogo tenha hoje")]
    [InlineData("v1", 'a')]
    [InlineData("v7", 'f')]
    public void ProjetarDistribuicao_QuadroFixado_RamoDoCodigoCongelado(string versaoCongelada, char caractereDoHash)
    {
        ConfiguracaoDistribuicaoVagas configuracao = DistribuicaoFixadaNoEdital(
            ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), versaoCongelada, new string(caractereDoHash, 64)));

        ConfiguracaoDistribuicaoVagasDto dto = ProjecaoDasVagas.ProjetarDistribuicao(configuracao, QuantidadesDeTeste.Nenhuma);

        dto.RamoDaDistribuicao.Should().Be(ModoDeMontagemDoQuadroDeVagas.QuadroFixadoNoEdital.Codigo());
        dto.RegraDistribuicao.Versao.Should().Be(versaoCongelada);
    }

    [Theory(DisplayName = "O ramo da Lei de Cotas sai do código da regra congelada, qualquer que seja a versão que o catálogo tenha hoje")]
    [InlineData("DISTRIBUICAO_LEI_12711", "v1")]
    [InlineData("DISTRIBUICAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "v3")]
    public void ProjetarDistribuicao_LeiDeCotas_RamoDoCodigoCongelado(string codigoCongelado, string versaoCongelada)
    {
        ConfiguracaoDistribuicaoVagas configuracao = DistribuicaoDaLeiDeCotas(
            ReferenciaRegra.De(codigoCongelado, versaoCongelada, new string('c', 64)));

        ConfiguracaoDistribuicaoVagasDto dto = ProjecaoDasVagas.ProjetarDistribuicao(configuracao, QuantidadesDeTeste.DeUmValor(OpcaoPelasCotasDaLei.Dado));

        dto.RamoDaDistribuicao.Should().Be(ModoDeMontagemDoQuadroDeVagas.LeiDeCotas.Codigo());
        dto.RegraDistribuicao.Codigo.Should().Be(codigoCongelado);
    }

    [Fact]
    public void ProjetarPreenchimento_SemDeclaracao_RetornaNulo() =>
        ProjecaoDasVagas.ProjetarPreenchimento(null).Should().BeNull();

    [Fact]
    public void ProjetarPreenchimento_DeclaracaoValida_PreservaRegrasEListas()
    {
        ConfiguracaoDistribuicaoVagas oferta = DistribuicaoFixadaNoEdital(
            ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)));
        PreenchimentoDeclarado declarado = RegrasDoPreenchimentoDeTeste.Ampla(RegrasDoPreenchimentoDeTeste.Ocupacao, RegrasDoPreenchimentoDeTeste.Quadro);
        PreenchimentoDasVagas preenchimento = RegrasDoPreenchimentoDasVagas.Planejar([oferta], declarado).Value!;
        PreenchimentoDasVagasDto dto = ProjecaoDasVagas.ProjetarPreenchimento(preenchimento)!;
        dto.RegraDeOcupacao.Codigo.Should().Be("OCUPACAO_AC_DE_TESTE");
        dto.RegraDoQuadroDeRemanejamento.Codigo.Should().Be("QUADRO_AC_DE_TESTE");
        dto.RegraDoMomentoDoRemanejamento.Should().BeEquivalentTo(new { Codigo = preenchimento.RegraDoMomento!.Codigo, preenchimento.RegraDoMomento.Versao, preenchimento.RegraDoMomento.Hash });
        dto.OrdemDeOcupacao.Should().Equal("AC");
        dto.QuadroDeRemanejamento.Should().ContainSingle().Which.Destinos.Should().BeEmpty();
    }

    [Fact]
    public void ProjetarPreenchimento_SemRegraDoMomento_PreservaRegrasEListas()
    {
        ConfiguracaoDistribuicaoVagas oferta = DistribuicaoFixadaNoEdital(
            ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)));
        PreenchimentoDeclarado declarado = RegrasDoPreenchimentoDeTeste.Ampla(RegrasDoPreenchimentoDeTeste.Ocupacao, RegrasDoPreenchimentoDeTeste.Quadro);
        PreenchimentoDasVagas planejado = RegrasDoPreenchimentoDasVagas.Planejar([oferta], declarado).Value!;
        PreenchimentoDasVagas preenchimento = PreenchimentoDasVagas.Criar(planejado.RegraDeOcupacao, planejado.RegraDoQuadro, null, planejado.ItensAceitos());
        PreenchimentoDasVagasDto dto = ProjecaoDasVagas.ProjetarPreenchimento(preenchimento)!;
        dto.RegraDeOcupacao.Codigo.Should().Be("OCUPACAO_AC_DE_TESTE");
        dto.RegraDoQuadroDeRemanejamento.Codigo.Should().Be("QUADRO_AC_DE_TESTE");
        dto.RegraDoMomentoDoRemanejamento.Should().BeNull();
        dto.OrdemDeOcupacao.Should().Equal("AC");
        dto.QuadroDeRemanejamento.Should().ContainSingle().Which.Destinos.Should().BeEmpty();
    }

    [Fact]
    public void ProjetarPreenchimento_Serializado_PreservaNomesEOrdem()
    {
        ReferenciaRegra regra = ReferenciaRegra.De("REGRA", "v1", new string('a', 64));
        PreenchimentoDeclarado declarado = new(new(null), new(null), null, ["PCD", "AC"], [new("PCD", ["AC"]), new("AC", null)]);
        PreenchimentoDasVagas preenchimento = PreenchimentoDasVagas.Criar(regra, regra, regra, PreenchimentoDasVagas.ConferirForma(declarado).Itens);
        JsonElement json = JsonSerializer.SerializeToElement(ProjecaoDasVagas.ProjetarPreenchimento(preenchimento), JsonSerializerOptions.Web);
        json.EnumerateObject().Select(p => p.Name).Should().Equal("regraDeOcupacao", "ordemDeOcupacao", "regraDoQuadroDeRemanejamento", "quadroDeRemanejamento", "regraDoMomentoDoRemanejamento");
        foreach (string nome in new[] { "regraDeOcupacao", "regraDoQuadroDeRemanejamento", "regraDoMomentoDoRemanejamento" })
            json.GetProperty(nome).EnumerateObject().Select(p => p.Name).Should().Equal("codigo", "versao", "hash");
        json.GetProperty("ordemDeOcupacao").EnumerateArray().Select(e => e.GetString()).Should().Equal("PCD", "AC");
        ConferirLinhas(json);
    }

    private static void ConferirLinhas(JsonElement json)
    {
        JsonElement[] linhas = json.GetProperty("quadroDeRemanejamento").EnumerateArray().ToArray();
        linhas.Select(l => l.GetProperty("modalidadeCodigo").GetString()).Should().Equal("PCD", "AC");
        foreach (JsonElement linha in linhas) linha.EnumerateObject().Select(p => p.Name).Should().Equal("modalidadeCodigo", "destinos");
        linhas[0].GetProperty("destinos").EnumerateArray().Select(e => e.GetString()).Should().Equal("AC");
        linhas[1].GetProperty("destinos").GetArrayLength().Should().Be(0);
    }

    private static ConfiguracaoDistribuicaoVagas DistribuicaoFixadaNoEdital(ReferenciaRegra regraDistribuicao) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = 50,
                PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = regraDistribuicao,
                Modalidades = [NovaModalidade(ModalidadesFederaisLei12711.Ac, NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas, 50)],
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ConfiguracaoDistribuicaoVagas DistribuicaoDaLeiDeCotas(ReferenciaRegra regraDistribuicao) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = 40,
                PercentualDaReservaLegal = 0.5m,
                RegraDeDistribuicao = regraDistribuicao,
                RegraDeAjuste = ReferenciaRegra.De(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo(), "v1", new string('d', 64)),
                ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(Guid.CreateVersion7(), "2022", 50m, 10m, 10m, "Censo 2022").Value!,
                Modalidades = ModalidadesDaLeiDeCotas(),
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static List<ModalidadeSelecionada> ModalidadesDaLeiDeCotas() =>
    [
        .. ModalidadesFederaisLei12711.Codigos.Select(codigo => NovaModalidade(
            codigo, NaturezaLegalModalidade.CotaReservada, ComposicaoVagasModalidade.DentroDaReservaLegal, quantidade: null, RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento)),
        NovaModalidade(ModalidadesFederaisLei12711.Ac, NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas, quantidade: null),
    ];

    private static ModalidadeSelecionada NovaModalidade(
        string codigo,
        NaturezaLegalModalidade natureza,
        ComposicaoVagasModalidade composicao,
        int? quantidade,
        RegraRemanejamentoModalidade? remanejamento = null) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza, composicao) with { RegraRemanejamento = remanejamento, BaseLegal = "base legal" }, quantidade).Value!;
}
