namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class PublicacaoDasExigenciasEmFormulariosAusentesTests
{
    [Fact]
    public void Conferir_DuasExigenciasEmFormulariosAusentes_ApresentaCadaCausaNoSeuCampo()
    {
        FaseCronograma fase = FaseQueResponde(1, "INSCRICAO", inscricao: true, isencao: true);
        ProcessoSeletivo processo = ProcessoComFases(fase);
        DefinirRegrasDeDocumento(processo, Exigencia(fase.Id, papel: PapelDoFormularioDeTeste.Inscricao),
            Exigencia(fase.Id, papel: PapelDoFormularioDeTeste.IsencaoTaxa)).IsSuccess.Should().BeTrue();

        FieldError[] causas = CausasQueImpedemCongelar.De(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente).ToArray();

        causas.Select(static causa => causa.Field).Should().Equal(
            "exigencias[0].momento.formularioCodigo", "exigencias[1].momento.formularioCodigo");
        PonteiroNoDocumento.Converter(causas, processo.Declaracao().Origem).Select(static causa => causa.Field)
            .Should().Equal("/documentosExigidos/exigencias/0/formularioCodigo", "/documentosExigidos/exigencias/1/formularioCodigo");
    }
}
