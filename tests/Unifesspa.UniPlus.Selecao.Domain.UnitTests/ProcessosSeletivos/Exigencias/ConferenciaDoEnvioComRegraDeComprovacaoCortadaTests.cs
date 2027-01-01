namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta.DocumentoDaColetaEDasExigenciasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

/// <summary>
/// A regra de comprovação cortada porque um documento dela foi recusado leva a cobrança de envio embora das regras
/// adotadas. A cobrança do documento que ficou sem regra é nula (não se sabe), e a conferência do envio não compara
/// apresentações com ela; a cobrança dos outros documentos continua sendo conferida. A aplicabilidade vem da própria
/// exigência indicada e continua conferida sem a cobrança.
/// </summary>
public sealed class ConferenciaDoEnvioComRegraDeComprovacaoCortadaTests
{
    private const string FaseInexistente = "fase_que_nao_existe";

    [Fact(DisplayName = "A indicada sem regra adotada não gera recusa de apresentações por causa de outro documento recusado")]
    public void IndicadaComRegraCortada_NaoRecusaAsApresentacoes()
    {
        ConfiguracaoDeclarada configuracao = LerCom(
            [
                Grupo(0, FormaDeComprovacao.TodosOsItens, Folha(0, "foto"), Folha(1, "comprovante").ComQuantidade(2)),
                Folha(1, "declaracao").ComQuantidade(2),
            ],
            Exigencia(0, "foto", fase: FaseInexistente),
            Exigencia(1, "comprovante", fase: ExigenciasLidasDeTeste.FaseDeResultado),
            Exigencia(2, "declaracao", fase: ExigenciasLidasDeTeste.FaseDeResultado) with { ExigenciaDeEnvioChave = "comprovante" });

        Envio(configuracao).Should().BeEmpty();
    }

    [Fact(DisplayName = "A indicada condicional sem regra adotada continua recusada por não alcançar o público")]
    public void IndicadaCondicionalComRegraCortada_RecusaOPublicoNaoAlcancado()
    {
        ConfiguracaoDeclarada configuracao = LerCom(
            [
                Grupo(0, FormaDeComprovacao.TodosOsItens, Folha(0, "foto"), Folha(1, "comprovante")),
                Folha(1, "declaracao"),
            ],
            Exigencia(0, "foto", fase: FaseInexistente),
            Exigencia(1, "comprovante", fase: ExigenciasLidasDeTeste.FaseDeResultado).Condicional([Condicao("COR_RACA", "IGUAL", Texto("PARDA"))]),
            Exigencia(2, "declaracao", fase: ExigenciasLidasDeTeste.FaseDeResultado) with { ExigenciaDeEnvioChave = "comprovante" });

        Envio(configuracao).Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("exigencias[1].exigenciaDeEnvioChave", DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaoAlcancaOPublico));
    }

    [Fact(DisplayName = "A dependente sem regra adotada não gera recusa de apresentações por causa de outro documento recusado")]
    public void DependenteComRegraCortada_NaoRecusaAsApresentacoes()
    {
        ConfiguracaoDeclarada configuracao = LerCom(
            [
                Grupo(0, FormaDeComprovacao.TodosOsItens, Folha(0, "foto"), Folha(1, "declaracao").ComQuantidade(2)),
                Folha(1, "comprovante"),
            ],
            Exigencia(0, "foto", fase: FaseInexistente),
            Exigencia(1, "comprovante", fase: ExigenciasLidasDeTeste.FaseDeResultado),
            Exigencia(2, "declaracao", fase: ExigenciasLidasDeTeste.FaseDeResultado) with { ExigenciaDeEnvioChave = "comprovante" });

        Envio(configuracao).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com as regras íntegras e apresentações mesmo incompatíveis, a recusa verdadeira continua, com erro em outro documento")]
    public void RegrasIntegrasComApresentacoesIncompativeis_RecusaContinua()
    {
        ConfiguracaoDeclarada configuracao = LerCom(
            [
                Folha(0, "comprovante"),
                Folha(1, "declaracao").ComQuantidade(2),
                Folha(2, "terceiro"),
            ],
            Exigencia(0, "comprovante", fase: ExigenciasLidasDeTeste.FaseDeResultado),
            Exigencia(1, "declaracao", fase: ExigenciasLidasDeTeste.FaseDeResultado) with { ExigenciaDeEnvioChave = "comprovante" },
            Exigencia(2, "terceiro", fase: FaseInexistente));

        Envio(configuracao).Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("exigencias[1].exigenciaDeEnvioChave", DocumentoExigidoErrorCodes.ApresentacoesIncompativeisComAExigenciaDeEnvio));
    }

    private static ConfiguracaoDeclarada LerCom(RegraDeComprovacaoNoDocumento[] regras, params ExigenciaNoDocumento[] exigencias) =>
        LerConfiguracao([], new ExigenciasNoDocumento(exigencias, regras));

    private static IReadOnlyList<FieldError> Envio(ConfiguracaoDeclarada configuracao) =>
        ConferenciaDaExigenciaDeEnvio.Conferir(VinculoDeEnvio.DaConfiguracao(configuracao));
}
