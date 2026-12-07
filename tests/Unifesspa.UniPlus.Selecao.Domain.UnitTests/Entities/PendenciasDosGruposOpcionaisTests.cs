namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class PendenciasDosGruposOpcionaisTests
{
    [Fact]
    public void Pendencias_DoisGruposQueAlimentamAgregados_RetornaCamposEGruposNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, [], [Grupo("FAMILIA", "MEMBRO_RENDA", 0), Grupo("DOMICILIO", "MEMBRO_DESPESA", 1)]).IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("AGREGADO_RENDA"), DerivadoParaDespesa()]).IsSuccess.Should().BeTrue();
        Dictionary<string, string> agregados = new(StringComparer.Ordinal) { ["AGREGADO_RENDA"] = "MEMBRO_RENDA", ["AGREGADO_DESPESA"] = "MEMBRO_DESPESA" };

        IReadOnlyList<DomainError> recusas = PendenciasDosDados.PendenciasDeGrupoQueAlimentaAgregado(processo.Declaracao(), agregados);

        recusas.Select(static recusa => recusa.Message).Should().SatisfyRespectively(
            mensagem => mensagem.Should().Contain("campo 'MEMBRO_RENDA'"), mensagem => mensagem.Should().Contain("grupo 'FAMILIA'"),
            mensagem => mensagem.Should().Contain("campo 'MEMBRO_DESPESA'"), mensagem => mensagem.Should().Contain("grupo 'DOMICILIO'"));
    }

    private static GrupoColetado Grupo(string codigo, string campo, int ordem) =>
        GrupoColetadoDeTeste.Agrupando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Nunca)
            .ComCampos(DadoColetadoDeTeste.Coletando(campo, 0).ComObrigatoriedade(Obrigatoriedade.Nunca).Construir()).Construir();

    private static ConfiguracaoDerivacaoDado DerivadoParaDespesa() =>
        ConfiguracaoDerivacaoDado.Criar("OUTRO_DERIVADO", DerivadoQueDependeDe("AGREGADO_DESPESA").Regras).Value!;
}
