namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>De onde vêm as opções de um dado coletado e quais são elas na configuração do processo.</summary>
public static class OpcoesDoProcessoPorDado
{
    /// <summary>A origem das opções de um campo coletado: a copiada do catálogo, salvo condição e recurso de atendimento, que são sempre do processo porque o atendimento especializado é o dono deles.</summary>
    public static OrigemValoresColeta OrigemDasOpcoes(FatoColetado fato)
    {
        ArgumentNullException.ThrowIfNull(fato);
        return AtendimentoEspecializado.ImpoeOrigemDoFato(fato.FatoCodigo)
            ? OrigemValoresColeta.OpcoesDoProcesso
            : fato.OrigemValores;
    }

    /// <summary>As opções do processo para o dado: as do atendimento especializado, quando ele gere o dado, ou as configuradas.</summary>
    public static IReadOnlyList<OpcaoDoProcesso> OpcoesDoProcesso(ConfiguracaoDeclarada configuracao, string dadoCodigo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentException.ThrowIfNullOrWhiteSpace(dadoCodigo);

        if (AtendimentoEspecializado.GereOpcoesDoFato(dadoCodigo))
        {
            return configuracao.Vagas.AtendimentoEspecializado?.OpcoesDoFato(dadoCodigo) ?? [];
        }

        return [.. configuracao.Coleta.OpcoesDeclaradas
            .Where(o => string.Equals(o.DadoCodigo, dadoCodigo, StringComparison.Ordinal))
            .OrderBy(static o => o.Ordem)
            .ThenBy(static o => o.Codigo, StringComparer.Ordinal)
            .Select(static o => new OpcaoDoProcesso(o.Codigo, o.Rotulo, o.Ordem))];
    }
}
