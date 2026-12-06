namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class RecusasDeMunicipioDoFadaForaDaAreaTests
{
    private static DadoColetado Dado(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ComRotulo("Município").DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComOrigem(OrigemValoresColeta.MunicipiosDoFada).Construir();

    private static ConfiguracaoDoFada Fada(params (string CodigoIbge, string Nome, string Uf)[] municipios) =>
        ConfiguracaoDoFada.Criar(ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('a', 64)), 1.20m, null, null,
            new BaseLegalCongelada(Guid.NewGuid(), "BASE", "PORTARIA", "Portaria", "Base", [.. municipios])).Value!;

    private static DocumentoExigido Exigencia(Guid fase, string dado, string tipo) => new Cenarios.DocumentoExigidoBuilder()
        .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, tipo, "ACADEMICO", ProtecaoDoDocumentoDeTeste.Pessoal))
        .ComMomento(new MomentoDaExigencia(fase, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao)))
        .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional,
            [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement("1505536")).Value!]))
        .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [BaseLegalResolvida()]))
        .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null, null))
        .ComDados(null).Criar().Value!;

    private static ProcessoSeletivo ProcessoComDuasCondicoesVivas()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirFada(true, Fada(("1504208", "Marabá", "PA"), ("1505536", "Parauapebas", "PA"))).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao([Dado("MUNICIPIO_A", 0), Dado("MUNICIPIO_B", 1)]).IsSuccess.Should().BeTrue();
        ExigirDocumentos(processo, Exigencia(FaseDoResultado(processo), "MUNICIPIO_A", "TIPO_A"), Exigencia(FaseDoResultado(processo), "MUNICIPIO_B", "TIPO_B"));
        return processo;
    }

    private static ProcessoSeletivo ProcessoComDuasCondicoes()
    {
        ProcessoSeletivo processo = ProcessoComDuasCondicoesVivas();
        processo.DefinirItensNaFaseDaImportacao([]).IsSuccess.Should().BeTrue();
        processo.DefinirFada(true, Fada(("1504208", "Marabá", "PA"))).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao([Dado("MUNICIPIO_A", 0), Dado("MUNICIPIO_B", 1)]).IsSuccess.Should().BeTrue();
        return processo;
    }

    [Fact]
    public void DefinirFada_DoisDadosComMunicipiosForaDaNovaArea_DevolveTodasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoComDuasCondicoesVivas();
        Result resultado = processo.DefinirFada(true, Fada(("1504208", "Marabá", "PA")));
        resultado.Errors.Select(c => (c.Field, c.Error.Code, c.Origem, c.Error.Message)).Should().Equal(
            ("fada", "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva", "MUNICIPIO_A", Mensagem("MUNICIPIO_A")),
            ("fada", "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva", "MUNICIPIO_B", Mensagem("MUNICIPIO_B")));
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
            (null, "ProcessoSeletivo.FadaAplicaSemConfiguracao", null));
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
            ("fada", "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva", "MUNICIPIO_A"),
            ("fada", "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva", "MUNICIPIO_B"));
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
