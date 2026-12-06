namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;

public sealed class OrdemDasRecusasDasModalidadesTests
{
    private static OrigemNoDocumento Origem() => new(new Dictionary<string, IReadOnlyList<int>> { ["distribuicaoVagas"] = [1, 0] }, []);

    [Fact]
    public void ModalidadeDefeituosaEmDuasOfertas_ForaDaOrdemCanonica_ApontaPrimeiraDoDocumento()
    {
        ModalidadeSelecionada cota = CotaDaLei("COTA", PredicadoDnf.SemClausula);
        ConfiguracaoDistribuicaoVagas[] ofertas = ApoioDasRecusasDeVagas.Ofertas([Ampla(), cota], [Ampla(), cota]);
        PonteiroNoDocumento.Converter(RegrasDasModalidadesNasOfertas.RegraIncoerenteComANatureza(ofertas, Origem()), Origem())
            .Select(r => (r.Field, r.Error.Code)).Should().Equal(
                ("/distribuicaoVagas/0/modalidades/1/codigo", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza));
    }

    [Fact]
    public void DocumentoComOfertasForaDeOrdem_RecusaPrimeiraOcorrenciaDaModalidade()
    {
        DistribuicoesLidas lidas = LeituraDasDistribuicoesDeVagas.Ler(
            [Distribuicao(1, OfertaViva), Distribuicao(0, OfertaDeMedicina)], Cadastros());
        ConfiguracaoDistribuicaoVagas[] ofertas = [.. lidas.Adotadas.Select(static lida => lida.Distribuicao!)];
        OrigemNoDocumento origem = lidas.Origem();
        PonteiroNoDocumento.Converter(RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(ofertas, origem), origem)
            .Select(r => (r.Field, r.Error.Code)).Should().Equal(
                ("/distribuicaoVagas/0/modalidades/1/codigo", ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza));
    }

    [Fact]
    public void ParesEmOfertasForaDaOrdemCanonica_SeguemOrdemDoDocumento()
    {
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas(
            [Ampla(), CotaDaLei("COTA_A", PredicadoDnf.SemClausula), AcaoAfirmativa("ACAO_A", PredicadoDnf.SemClausula)],
            [Ampla(), CotaDaLei("COTA_Z", PredicadoDnf.SemClausula), AcaoAfirmativa("ACAO_Z", PredicadoDnf.SemClausula)]))
            .ComOrigemDoDocumento(Origem());
        IReadOnlyList<FieldError> recusas = ExclusividadeEntreCotaEAcaoAfirmativa.RecusasDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao);
        recusas.Select(r => r.Field).Should().Equal("distribuicaoVagas[1].modalidadeIds[2]", "distribuicaoVagas[0].modalidadeIds[2]",
            "distribuicaoVagas[1].modalidadeIds[2]", "distribuicaoVagas[0].modalidadeIds[2]");
        recusas.Select(r => r.Error.Message).Should().SatisfyRespectively(
            m => m.Should().Contain("cota COTA_Z —").And.Contain("ação afirmativa ACAO_Z —"),
            m => m.Should().Contain("cota COTA_Z —").And.Contain("ação afirmativa ACAO_A —"),
            m => m.Should().Contain("cota COTA_A —").And.Contain("ação afirmativa ACAO_Z —"),
            m => m.Should().Contain("cota COTA_A —").And.Contain("ação afirmativa ACAO_A —"));
    }
}
