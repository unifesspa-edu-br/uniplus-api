namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class ExigenciasComFormularioRecusadoTests
{
    [Fact]
    public void Conferir_FormularioRecusadoEOutroAusente_RecusaSomenteOAusente()
    {
        FaseCronograma fase = FaseQueResponde(1, "INSCRICAO", inscricao: true, isencao: true);
        ProcessoSeletivo processo = ProcessoComFases(fase);
        DefinirRegrasDeDocumento(processo, Exigencia(fase.Id, papel: PapelDoFormularioDeTeste.Inscricao),
            Exigencia(fase.Id, papel: PapelDoFormularioDeTeste.IsencaoTaxa)).IsSuccess.Should().BeTrue();
        string codigo = FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao).Valor;
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.SoComPartesRecusadas([new("formularios", codigo, 0, new FieldError("/formularios/0/faseChave", new DomainError("teste", "Recusado")))]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], [codigo]),
        ]);
        ConfiguracaoDeclarada configuracao = processo.Declaracao().ComOrigemDoDocumento(origem);
        CausasQueImpedemCongelar.De(configuracao, CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)
            .Select(static causa => causa.Field).Should().Equal("exigencias[1].momento.formularioCodigo");
    }
}
