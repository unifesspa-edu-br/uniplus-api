namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoFadaComMunicipios;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;
using static Unifesspa.UniPlus.Testes.Compartilhado.ApoioDoDadoDeMunicipioDoFada;

public sealed class RecusasDeMunicipioDoFadaForaDaAreaTests
{
    private static DocumentoExigido Exigencia(Guid fase, string dado, string tipo) => DocumentoNaHabilitacao(fase, Guid.CreateVersion7(), tipo, "ACADEMICO")
        .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional,
            [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement("1505536")).Value!]))
        .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [BaseLegalResolvida()]))
        .ComDados(null).Criar().Value!;

    private static ProcessoSeletivo ProcessoComDuasCondicoesVivas()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        PrepararAreaComDoisMunicipios(processo, [Dado("MUNICIPIO_A", 0), Dado("MUNICIPIO_B", 1)]);
        ExigirDocumentos(processo, Exigencia(FaseDoResultado(processo), "MUNICIPIO_A", "TIPO_A"), Exigencia(FaseDoResultado(processo), "MUNICIPIO_B", "TIPO_B"));
        return processo;
    }

    private static ProcessoSeletivo ProcessoComDuasCondicoes()
    {
        ProcessoSeletivo processo = ProcessoComDuasCondicoesVivas();
        RetirarMunicipioDaArea(processo, [Dado("MUNICIPIO_A", 0), Dado("MUNICIPIO_B", 1)]);
        return processo;
    }

    [Fact]
    public void DefinirFada_DoisDadosComMunicipiosForaDaNovaArea_DevolveTodasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoComDuasCondicoesVivas();
        Result resultado = processo.DefinirFada(true, Fada(("1504208", "Marabá", "PA")));
        resultado.Errors.Select(c => (c.Field, c.Error.Code, c.Origem, c.Error.Message)).Should().Equal(
            ("fada", ProcessoSeletivoErrorCodes.MunicipioDoFadaReferenciadoPorCondicaoViva, "MUNICIPIO_A", Mensagem("MUNICIPIO_A")),
            ("fada", ProcessoSeletivoErrorCodes.MunicipioDoFadaReferenciadoPorCondicaoViva, "MUNICIPIO_B", Mensagem("MUNICIPIO_B")));
        processo.Fada!.Municipios.Should().HaveCount(2);
    }

    private static string Mensagem(string dado) =>
        $"Uma condição cita, no dado {dado} — Município, um município fora da área do Fator de Atenuação das Desigualdades de Acesso (FADA). Inclua o município na área ou corrija a condição.";

    [Fact]
    public void DefinirFada_ConfiguracaoIncoerente_DevolveSomenteRecusaDaConfiguracao()
    {
        ProcessoSeletivo processo = ProcessoComDuasCondicoesVivas();
        Result resultado = processo.DefinirFada(true, null);
        resultado.Errors.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            (null, ProcessoSeletivoErrorCodes.FadaAplicaSemConfiguracao, null));
    }

    [Fact]
    public void DefinirFada_SemCondicaoViva_AceitaNovaArea()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirItensNaFaseDaImportacao([Dado("MUNICIPIO_A", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirFada(true, Fada(("1504208", "Marabá", "PA"))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void MunicipiosForaDaArea_EmDoisDados_DevolveDuasRecusas()
    {
        ProcessoSeletivo processo = ProcessoComDuasCondicoes();
        PendenciasDosDados.RecusasDeMunicipioDoFadaForaDaArea(processo.Declaracao()).Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("fada", ProcessoSeletivoErrorCodes.MunicipioDoFadaReferenciadoPorCondicaoViva, "MUNICIPIO_A"),
            ("fada", ProcessoSeletivoErrorCodes.MunicipioDoFadaReferenciadoPorCondicaoViva, "MUNICIPIO_B"));
        VermelhosForaDoFormulario(processo).Should().Contain(item => item.Codigo == "dado_coletavel_municipio_citado_fora_da_area_do_fada");
    }

    [Fact]
    public void SemFada_NaoRepeteARecusaDaAusencia()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirFada(false, null).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao([Dado("MUNICIPIO_A", 0)]).IsSuccess.Should().BeTrue();
        PendenciasDosDados.RecusasDeMunicipioDoFadaForaDaArea(processo.Declaracao()).Should().BeEmpty();
        PendenciasDosDados.PendenciaDeDadoColetadoSemValoresOfertados(processo.Declaracao()).Should().NotBeNull();
        VermelhosForaDoFormulario(processo).Should().NotContain(item => item.Codigo == "dado_coletavel_municipio_citado_fora_da_area_do_fada");
    }
}
