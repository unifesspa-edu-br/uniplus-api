namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

internal static class ApoioDoFadaComMunicipios
{
    internal static DocumentoExigidoBuilder DocumentoNaHabilitacao(Guid fase, Guid tipoId, string tipo, string categoria) =>
        new DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(tipoId, tipo, tipo, categoria, ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(fase, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao)))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null, null));

    internal static DocumentoExigidoBuilder ComExigenciaPorMunicipioDeParauapebas(DocumentoExigidoBuilder documento, string dado) =>
        documento.ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional,
            [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement("1505536")).Value!]))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [BaseLegalResolvida()]));

    internal static void PrepararAreaComDoisMunicipios(ProcessoSeletivo processo, IReadOnlyList<DadoColetado> dados)
    {
        processo.DefinirFada(true, Fada(("1504208", "Marabá", "PA"), ("1505536", "Parauapebas", "PA"))).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao(dados).IsSuccess.Should().BeTrue();
    }

    internal static void RetirarMunicipioDaArea(ProcessoSeletivo processo, IReadOnlyList<DadoColetado> dados)
    {
        processo.DefinirItensNaFaseDaImportacao([]).IsSuccess.Should().BeTrue();
        processo.DefinirFada(true, Fada(("1504208", "Marabá", "PA"))).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao(dados).IsSuccess.Should().BeTrue();
    }

    internal static ConfiguracaoDoFada Fada(params (string CodigoIbge, string Nome, string Uf)[] municipios) =>
        ConfiguracaoDoFada.Criar(ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('a', 64)), 1.20m, null, null,
            new BaseLegalCongelada(Guid.NewGuid(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria Unifesspa nº 2514/2023", "Institui inclusão regional", [.. municipios])).Value!;
}
