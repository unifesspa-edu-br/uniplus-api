namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConfiguracaoAvaliavelDoProcessoTests
{
    [Fact(DisplayName = "A configuração da versão publicada conhece os formulários de recurso das fases e das etapas")]
    public void DoCongelado_FormulariosDeRecurso_DaFaseEDaEtapa()
    {
        ConfiguracaoAvaliavel configuracao = ConfiguracaoAvaliavelDoProcesso.DoCongelado(PublicadaComRecursos(), DefinicaoVazia(), []);

        configuracao.FormulariosDeRecurso.Select(static codigo => codigo.Valor)
            .Should().BeEquivalentTo(["RECURSO_DA_FASE", "RECURSO_DA_ETAPA", "RECURSO_RESULTADO"], "o processo de partida já declara o último");
    }

    private static ConfiguracaoPublicada PublicadaComRecursos()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — Inscrição");
        RecursoNaEtapaDeTeste.Declarar(processo.Etapas.Single(), "RECURSO_DA_ETAPA");
        ConfiguracaoPublicada conforme = DivulgacaoDeTeste.ConfiguracaoDe(processo);
        FaseCronograma habilitacao = HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(2, codigo: "HABILITACAO", formularioCodigo: "RECURSO_DA_FASE");

        return new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. processo.CronogramaFases, habilitacao]),
            conforme.Avaliacao, conforme.Vagas, conforme.Exigencias, conforme.Coleta, conforme.DivulgacaoETaxa, null);
    }

    private static DefinicaoAvaliavel DefinicaoVazia() => new(
        new DefinicaoFormulario([], [], []),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>(StringComparer.Ordinal),
        new Dictionary<string, ApresentacaoDoDado>(StringComparer.Ordinal));
}
