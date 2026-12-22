namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// O prazo de recurso que a publicação de um resultado preliminar abriu, gravado junto com o ato e nunca alterado: a
/// retificação posterior do edital ou do calendário não muda o prazo já divulgado (UNI-REQ-0093). O item do edital e o ciclo
/// são os do ato; o que o edital declarava está na versão gravada.
/// </summary>
public sealed class PrazoDeRecurso : IForensicEntity
{
    private PrazoDeRecurso() { }

    public Guid Id { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>O ato que publicou o resultado preliminar e abriu o prazo.</summary>
    public Guid AtoId { get; private init; }

    /// <summary>A versão da configuração que rege o prazo.</summary>
    public Guid VersaoConfiguracaoId { get; private init; }

    /// <summary>Primeiro instante em que o recurso é aceito: o da publicação do ato.</summary>
    public DateTimeOffset InicioDaAdmissao { get; private init; }

    /// <summary>Instante em que a contagem do prazo começa.</summary>
    public DateTimeOffset InicioDaContagem { get; private init; }

    /// <summary>Primeiro instante em que o recurso não é mais aceito.</summary>
    public DateTimeOffset FimExclusivo { get; private init; }

    /// <summary>O período gravado.</summary>
    public PeriodoDoPrazoDeRecurso Periodo => new(InicioDaAdmissao, InicioDaContagem, FimExclusivo);

    /// <summary>
    /// Registra o prazo aberto pelo ato, com os instantes em UTC. O prazo de uma correção, ou que não começa na publicação do
    /// ato, é erro de programação: quem o calcula já decidiu que a publicação abre prazo.
    /// </summary>
    public static PrazoDeRecurso Abrir(AtoDoProcesso ato, Guid versaoConfiguracaoId, PeriodoDoPrazoDeRecurso periodo)
    {
        ArgumentNullException.ThrowIfNull(ato);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        Conferir(ato, periodo);

        return new()
        {
            Id = Guid.CreateVersion7(ato.PublicadoEm),
            ProcessoSeletivoId = ato.ProcessoSeletivoId,
            AtoId = ato.Id,
            VersaoConfiguracaoId = versaoConfiguracaoId,
            InicioDaAdmissao = periodo.InicioDaAdmissao.ToUniversalTime(),
            InicioDaContagem = periodo.InicioDaContagem.ToUniversalTime(),
            FimExclusivo = periodo.FimExclusivo.ToUniversalTime(),
        };
    }

    private static void Conferir(AtoDoProcesso ato, PeriodoDoPrazoDeRecurso periodo)
    {
        if (ato.AtoCorrigidoId is not null)
        {
            throw new ArgumentException("A correção de um ato não abre prazo de recurso.", nameof(ato));
        }

        // O período já vem na precisão do banco, em microssegundos.
        if (periodo.InicioDaAdmissao != ato.PublicadoEm.TruncadoEmMicrossegundos())
        {
            throw new ArgumentException("O prazo de recurso começa na publicação do ato que o abre.", nameof(periodo));
        }
    }
}
