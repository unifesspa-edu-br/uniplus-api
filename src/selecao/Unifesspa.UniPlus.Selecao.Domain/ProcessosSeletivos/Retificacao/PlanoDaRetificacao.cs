namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As mudanças do documento a aplicar ao processo publicado.</summary>
public sealed record PlanoDaRetificacao(PeriodosRetificados Periodos, ExigenciasDeclaradas? Exigencias, InclusoesLidas? Inclusoes = null, ManifestacaoDeInteresse? Manifestacao = null, FormulariosDaRetificacao? Formularios = null)
{
    /// <summary>Preenchimento das vagas declarado na retificação.</summary>
    public PreenchimentoDasVagas? Preenchimento { get; init; }

    /// <summary>Versão da regra de ordem de alocação declarada na retificação; nulo mantém a do processo.</summary>
    public ReferenciaRegra? OrdemDeAlocacao { get; init; }

    /// <summary>Regras lidas das bancas que permanecem no processo.</summary>
    public BancasMantidasLidas? BancasMantidas { get; init; }

    /// <summary>Bancas ausentes do documento enviado.</summary>
    public IReadOnlyList<BancaRetirada> BancasRetiradas { get; init; } = [];

    /// <summary>Fases e etapas retiradas da configuração.</summary>
    public CronogramaRetificado? Cronograma { get; init; }

    /// <summary>Número da versão que será criada pela retificação.</summary>
    public int NumeroDaVersaoNova { get; init; }

    public bool MudaOTipoDeAtoDeReferenciaDaAnalise { get; init; }

    public string? TipoDeAtoDeReferenciaDaAnalise { get; init; }

    internal IReadOnlyList<MotivoComLugar> MotivosQueSaem { get; init; } = [];

    internal BancasResponsaveisDosProdutosLidas? BancasResponsaveisDosProdutos { get; init; }

    internal AssinantesDasFasesLidos? AssinantesDasFases { get; init; }

    /// <summary>Plano que altera somente os períodos.</summary>
    public static PlanoDaRetificacao DosPeriodos(PeriodosRetificados periodos) => new(periodos, null);

    internal void RetirarBancas(List<IdentidadeDaBanca> existentes)
    {
        foreach (BancaRetirada retirada in BancasRetiradas)
        {
            existentes.Single(identidade => identidade.Id == retirada.Id).RetirarNaVersao(NumeroDaVersaoNova);
            RetirarAsCadastradasAoLadoDe(retirada.Id, existentes);
        }
    }

    // A banca que a unidade cadastrou só existe ao lado da declarada: sai na mesma versão que ela.
    private void RetirarAsCadastradasAoLadoDe(Guid origem, List<IdentidadeDaBanca> existentes)
    {
        foreach (IdentidadeDaBanca cadastrada in existentes.Where(identidade => identidade.BancaDeOrigemId == origem && !identidade.EstaRetirada()))
        {
            cadastrada.RetirarNaVersao(NumeroDaVersaoNova);
        }
    }

    internal ConferenciasDasBancasPorChave ConferenciasDasBancas(List<IdentidadeDaBanca> existentes) =>
        (Inclusoes?.ConferenciasDasFases ?? new([])).Com(Inclusoes?.ConferenciasDasEtapas ?? new([]))
            .Com(BancasMantidas?.ConferenciasDasBancas(existentes) ?? new([]));

    internal Result<PlanoAplicadoDaRetificacao> Planejar(ConfiguracaoDeclarada declaracao)
    {
        MudancaDaConfiguracao mudanca = Exigencias is null ? new() : new()
        {
            DocumentosExigidos = Troca.Substituindo(declaracao.Exigencias.DocumentosExigidos, Exigencias.DocumentosExigidos),
            RegrasDeComprovacao = Troca.Substituindo(declaracao.Exigencias.RegrasDeComprovacao, Exigencias.RegrasDeComprovacao),
        };
        if (Formularios is not null)
        {
            MudancaDaConfiguracao retirada = Formularios.Mudanca(declaracao, Inclusoes?.FormulariosNovos?.Coleta);
            mudanca = mudanca with { Formularios = retirada.Formularios, Campos = retirada.Campos, GruposColetados = retirada.GruposColetados, TermosExigidos = retirada.TermosExigidos };
        }
        return PlanoAplicadoDaRetificacao.Planejar(declaracao, ComCronograma(mudanca), this);
    }
    private MudancaDaConfiguracao ComCronograma(MudancaDaConfiguracao mudanca)
    {
        if (Inclusoes is null && Cronograma?.HaRetiradas != true) return mudanca;
        return mudanca with
        {
            CronogramaFases = TrocaDasFases(),
            Etapas = TrocaDasEtapas(),
        };
    }

    private Troca<FaseCronograma> TrocaDasFases() =>
        Cronograma?.TrocaDasFases(Inclusoes?.Fases ?? []) ?? Troca.Substituindo([], Inclusoes?.Fases ?? []);

    private Troca<EtapaProcesso> TrocaDasEtapas() =>
        Cronograma?.TrocaDasEtapas(Inclusoes?.Etapas ?? []) ?? Troca.Substituindo([], Inclusoes?.Etapas ?? []);
}
