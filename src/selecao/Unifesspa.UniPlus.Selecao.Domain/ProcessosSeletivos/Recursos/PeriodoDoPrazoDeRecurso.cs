namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Extensions;

/// <summary>Os limites de admissão e contagem do prazo de recurso.</summary>
/// <remarks>Como todo struct, o valor default pode ser criado sem validação e não representa um período válido.</remarks>
public readonly record struct PeriodoDoPrazoDeRecurso
{
    /// <summary>Cria o período com os limites em microssegundos.</summary>
    public PeriodoDoPrazoDeRecurso(DateTimeOffset inicioDaAdmissao, DateTimeOffset inicioDaContagem, DateTimeOffset fimExclusivo)
    {
        inicioDaAdmissao = inicioDaAdmissao.TruncadoEmMicrossegundos();
        inicioDaContagem = inicioDaContagem.TruncadoEmMicrossegundos();
        fimExclusivo = fimExclusivo.TruncadoEmMicrossegundos();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(inicioDaAdmissao, inicioDaContagem);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(inicioDaContagem, fimExclusivo);
        InicioDaAdmissao = inicioDaAdmissao;
        InicioDaContagem = inicioDaContagem;
        FimExclusivo = fimExclusivo;
    }

    /// <summary>Primeiro instante em que o recurso é admitido.</summary>
    public DateTimeOffset InicioDaAdmissao { get; }

    /// <summary>Instante em que começa a contagem do prazo.</summary>
    public DateTimeOffset InicioDaContagem { get; }

    /// <summary>Primeiro instante em que o recurso não é admitido.</summary>
    public DateTimeOffset FimExclusivo { get; }

    /// <summary>Informa se o instante está no período de admissão.</summary>
    public bool Admite(DateTimeOffset instante) => instante >= InicioDaAdmissao && !TerminouEm(instante);

    /// <summary>Informa se o período já terminou no instante. No instante exato do fim ele já terminou.</summary>
    public bool TerminouEm(DateTimeOffset instante) => instante >= FimExclusivo;
}
