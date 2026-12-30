namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O registro, feito por quem conduz a banca, de que a pessoa compareceu ou faltou à sessão. Não se altera nem se exclui: a correção
/// inclui outro registro, e <see cref="PresencaVigente"/> diz qual vale.
/// </summary>
public sealed class PresencaNaSessao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid ParticipacaoId { get; private init; }

    /// <summary>A ordem do registro entre os da mesma participação, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>A remarcação da sessão quando o registro foi feito; zero quando não houve nenhuma.</summary>
    public int NumeroDaRemarcacao { get; private init; }

    public SituacaoDaPresenca Situacao { get; private set; }

    /// <summary>O motivo do edital, que só a falta tem.</summary>
    public Guid? MotivoId { get; private set; }

    public byte[] SituacaoCifrada { get; private set; } = [];
    public byte[] SituacaoHmac { get; private set; } = [];

    public void GuardarSituacaoCifrada(byte[] cifrada, byte[] hmac)
    {
        SituacaoCifrada = cifrada ?? throw new ArgumentNullException(nameof(cifrada));
        SituacaoHmac = hmac ?? throw new ArgumentNullException(nameof(hmac));
    }

    public static void ConferirSituacao(SituacaoDaPresenca situacao, Guid? motivoId)
    {
        if ((situacao, motivoId) is not ((SituacaoDaPresenca.Presente, null) or (SituacaoDaPresenca.Falta, not null)))
        {
            throw new InvalidOperationException("Conteúdo da presença inválido.");
        }
    }

    public void RestaurarSituacao(SituacaoDaPresenca situacao, Guid? motivoId)
    {
        ConferirSituacao(situacao, motivoId);
        Situacao = situacao;
        MotivoId = motivoId;
    }

    /// <summary>Por que o registro anterior foi corrigido; nula no primeiro registro da pessoa na data da sessão.</summary>
    public TextoSensivelCifrado? Justificativa { get; private init; }

    public string RegistradaPorEmissor { get; private init; } = null!;
    public string RegistradaPorContaId { get; private init; } = null!;
    public DateTimeOffset RegistradaEm { get; private init; }

    private PresencaNaSessao() { }

    /// <summary>Cria o registro de presença ou falta que passou pela conferência.</summary>
    /// <param name="conferida">Os dados conferidos do registro.</param>
    /// <param name="numeroDaRemarcacao">A remarcação da sessão no momento do registro.</param>
    /// <param name="justificativa">A justificativa cifrada, obrigatória para correção.</param>
    /// <param name="autor">A pessoa que registra a presença.</param>
    /// <param name="instante">O instante do registro.</param>
    /// <exception cref="ArgumentNullException">A conferência, o autor ou a justificativa obrigatória é nula.</exception>
    public static PresencaNaSessao Registrar(
        PresencaConferida conferida, int numeroDaRemarcacao, TextoSensivelCifrado? justificativa, PessoaDaBanca autor, DateTimeOffset instante) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            ParticipacaoId = (conferida ?? throw new ArgumentNullException(nameof(conferida))).ParticipacaoId,
            Numero = conferida.Numero,
            NumeroDaRemarcacao = numeroDaRemarcacao,
            Situacao = conferida.Situacao,
            MotivoId = conferida.MotivoId,
            Justificativa = conferida.Corrige ? justificativa ?? throw new ArgumentNullException(nameof(justificativa)) : null,
            RegistradaPorEmissor = (autor ?? throw new ArgumentNullException(nameof(autor))).Emissor,
            RegistradaPorContaId = autor.ContaId,
            RegistradaEm = instante,
        };
}
