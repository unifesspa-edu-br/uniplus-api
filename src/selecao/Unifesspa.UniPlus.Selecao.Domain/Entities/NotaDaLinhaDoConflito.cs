namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class NotaDaLinhaDoConflito : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid LinhaDoConflitoId { get; private init; }
    public string AreaCodigo { get; private init; } = null!;
    public decimal Nota { get; private init; }
    public SituacaoDaProvaNoEnem Situacao { get; private init; }

    private NotaDaLinhaDoConflito() { }

    public static NotaDaLinhaDoConflito Criar(Guid linhaDoConflitoId, ResultadoDaAreaNoRetorno resultado)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(linhaDoConflitoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(resultado);
        if (!AreaDoEnem.Todas.Contains(resultado.Area))
        {
            throw new ArgumentException("Área do ENEM desconhecida.", nameof(resultado));
        }
        ArgumentOutOfRangeException.ThrowIfNegative(resultado.Nota, nameof(resultado));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resultado.Nota, EscalaDaNotaDoEnem.Maxima, nameof(resultado));
        if (!Enum.IsDefined(resultado.Situacao))
        {
            throw new ArgumentOutOfRangeException(nameof(resultado));
        }
        return new NotaDaLinhaDoConflito { LinhaDoConflitoId = linhaDoConflitoId, AreaCodigo = resultado.Area, Nota = resultado.Nota, Situacao = resultado.Situacao };
    }
}
