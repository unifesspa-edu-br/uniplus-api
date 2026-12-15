namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.DocumentoExigidoTestSupport;

public sealed class AplicabilidadeDoDocumentoExigidoTests
{
    // ── AplicavelPara ternário ──

    private static CondicaoGatilho CondicaoDe(string dado, Operador operador, string valorJson)
    {
        using JsonDocument documento = JsonDocument.Parse(valorJson);
        return CondicaoGatilho.Criar(0, dado, operador, documento.RootElement.Clone()).Value!;
    }

    [Fact(DisplayName = "AplicavelPara: GERAL é sempre Verdadeiro, gatilho nunca avaliado")]
    public void AplicavelPara_Geral_SempreVerdadeiro()
    {
        DocumentoExigido exigencia = Exigencia(Aplicabilidade.Geral).Value!;

        exigencia.AplicavelPara(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "AplicavelPara: CONDICIONAL sem condição viva (zero cláusulas) é Falso — estrutural, não ausência de dado")]
    public void AplicavelPara_CondicionalSemCondicoes_Falso()
    {
        DocumentoExigido exigencia = new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [])).Reidratar();

        exigencia.AplicavelPara(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Falso);
    }

    [Fact(DisplayName = "AplicavelPara: CONDICIONAL cujo dado não está resolvido é Indeterminado, nunca Falso")]
    public void AplicavelPara_CondicionalComDadoAusente_Indeterminado()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional, condicoes: [CondicaoDe("SEXO", Operador.Igual, "\"MASCULINO\"")]).Value!;

        exigencia.AplicavelPara(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "AplicavelPara: CONDICIONAL com dado resolvido avalia normalmente (Verdadeiro/Falso)")]
    public void AplicavelPara_CondicionalComDadoResolvido_AvaliaNormalmente()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional, condicoes: [CondicaoDe("SEXO", Operador.Igual, "\"MASCULINO\"")]).Value!;

        Dictionary<string, DadoResolvido> dados = new() { ["SEXO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("MASCULINO")) };
        exigencia.AplicavelPara(dados).Should().Be(Ternario.Verdadeiro);

        Dictionary<string, DadoResolvido> dadosDivergentes = new() { ["SEXO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("FEMININO")) };
        exigencia.AplicavelPara(dadosDivergentes).Should().Be(Ternario.Falso);
    }

    // ── PodeAlcancarModalidade com DIFERENTE/NENHUM_DE ──

    [Fact(DisplayName = "PodeAlcancarModalidade: MODALIDADE DIFERENTE X alcança qualquer modalidade que não seja X")]
    public void PodeAlcancarModalidade_Diferente_AlcancaModalidadeDivergente()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional, condicoes: [CondicaoDe("MODALIDADE", Operador.Diferente, "\"LB_PPI\"")]).Value!;

        exigencia.PodeAlcancarModalidade("AC", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeTrue();
        exigencia.PodeAlcancarModalidade("LB_PPI", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeFalse();
    }

    [Fact(DisplayName = "PodeAlcancarModalidade: MODALIDADE NENHUM_DE [...] alcança qualquer modalidade fora da lista")]
    public void PodeAlcancarModalidade_NaoEm_AlcancaModalidadeForaDaLista()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional,
            condicoes: [CondicaoDe("MODALIDADE", Operador.NenhumDe, "[\"LB_PPI\",\"LB_Q\"]")]).Value!;

        exigencia.PodeAlcancarModalidade("AC", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeTrue();
        exigencia.PodeAlcancarModalidade("LB_PPI", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeFalse();
        exigencia.PodeAlcancarModalidade("LB_Q", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeFalse();
    }

    // ── Não-expiração do laudo de deficiência permanente sai de GATILHO,
    // sem campo especial: TIPO_DEFICIENCIA ALGUM_DE/NENHUM_DE {valores permanentes} já é inteiramente
    // coberto pelos operadores/avaliação ternária + o vocabulário de deficiência
    // — os 3 cenários abaixo usam SÓ esse código já existente,
    // provando que nenhuma produção nova é necessária para a exceção de idade.

    private static readonly string[] ValoresPermanentes = ["TEA", "AMPUTACAO"];

    private static DocumentoExigido ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador operador, string valorJson) =>
        Exigencia(Aplicabilidade.Condicional, condicoes: [CondicaoDe("TIPO_DEFICIENCIA", operador, valorJson)]).Value!;

    [Fact(DisplayName = "Laudo PERMANENTE — exigência SEM idade (ALGUM_DE permanentes) é Verdadeiro, exigência COM idade (NENHUM_DE permanentes) é Falso")]
    public void AplicavelPara_TipoDeficienciaPermanente_ExcecaoDeIdadeResolveCorretamente()
    {
        string listaPermanentes = JsonSerializer.Serialize(ValoresPermanentes);
        DocumentoExigido semIdadeExigidaEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.AlgumDe, listaPermanentes);
        DocumentoExigido comIdadeExigidaNaoEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.NenhumDe, listaPermanentes);

        Dictionary<string, DadoResolvido> dados = new() { ["TIPO_DEFICIENCIA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("TEA")) };

        semIdadeExigidaEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Verdadeiro,
            "TEA é permanente — a exigência SEM idade máxima (gatilhada por ALGUM_DE permanentes) se aplica");
        comIdadeExigidaNaoEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Falso,
            "TEA é permanente — a exigência COM idade máxima (gatilhada por NENHUM_DE permanentes) NÃO se aplica");
    }

    [Fact(DisplayName = "Laudo NÃO-PERMANENTE — o oposto: exigência SEM idade é Falso, exigência COM idade é Verdadeiro")]
    public void AplicavelPara_TipoDeficienciaNaoPermanente_ExcecaoDeIdadeResolveCorretamente()
    {
        string listaPermanentes = JsonSerializer.Serialize(ValoresPermanentes);
        DocumentoExigido semIdadeExigidaEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.AlgumDe, listaPermanentes);
        DocumentoExigido comIdadeExigidaNaoEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.NenhumDe, listaPermanentes);

        Dictionary<string, DadoResolvido> dados = new() { ["TIPO_DEFICIENCIA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("DEPRESSAO")) };

        semIdadeExigidaEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Falso,
            "DEPRESSAO não é permanente — a exigência SEM idade máxima (gatilhada por ALGUM_DE permanentes) NÃO se aplica");
        comIdadeExigidaNaoEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Verdadeiro,
            "DEPRESSAO não é permanente — a exigência COM idade máxima (gatilhada por NENHUM_DE permanentes) se aplica");
    }

    [Fact(DisplayName = "TIPO_DEFICIENCIA ausente — AMBAS as exigências ficam Indeterminado (fail-closed, nunca 'nenhuma se aplica')")]
    public void AplicavelPara_TipoDeficienciaAusente_AmbasIndeterminado()
    {
        string listaPermanentes = JsonSerializer.Serialize(ValoresPermanentes);
        DocumentoExigido semIdadeExigidaEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.AlgumDe, listaPermanentes);
        DocumentoExigido comIdadeExigidaNaoEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.NenhumDe, listaPermanentes);

        Dictionary<string, DadoResolvido> semDados = [];

        semIdadeExigidaEmPermanentes.AplicavelPara(semDados).Should().Be(Ternario.Indeterminado);
        comIdadeExigidaNaoEmPermanentes.AplicavelPara(semDados).Should().Be(Ternario.Indeterminado);
    }
}
