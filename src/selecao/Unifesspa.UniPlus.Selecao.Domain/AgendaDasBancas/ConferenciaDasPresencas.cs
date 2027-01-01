namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// As conferências dos registros de presença e de falta, na ordem em que as recusas saem. A repetição de uma participação só é recusada
/// como repetição, e o registro só é comparado com o anterior quando o motivo dele é aceito.
/// </summary>
internal sealed class ConferenciaDasPresencas
{
    private const string CampoDaJustificativa = "justificativaDaCorrecao";
    private readonly IReadOnlyList<RegistroNoPedido> _todos;
    private readonly IReadOnlyList<RegistroNoPedido> _aConferir;
    private readonly RecusasDaSessaoPorRegistro _daSessao;

    private ConferenciaDasPresencas(IReadOnlyList<RegistroNoPedido> todos, RecusasDaSessaoPorRegistro daSessao)
    {
        _todos = todos;
        _aConferir = [.. todos.Where(static registro => !registro.Repetido)];
        _daSessao = daSessao;
    }

    internal static ConferenciaDasPresencas De(PresencasPedidas pedidas, PresencasLidas lidas, RecusasDaSessaoPorRegistro daSessao)
    {
        HashSet<Guid> vistas = [];
        return new([.. pedidas.Registros.Select((pedida, posicao) => new RegistroNoPedido(posicao, pedida,
            lidas.Participacoes.FirstOrDefault(participacao => participacao.ParticipacaoId == pedida.ParticipacaoId),
            RecusaDoMotivo(pedida, lidas.MotivosDaFalta),
            Repetido: pedida.ParticipacaoId is { } participacaoId && !vistas.Add(participacaoId)))], daSessao);
    }

    internal IEnumerable<FieldError> Recusas() =>
    [
        .. from registro in _todos where registro.Repetido
           select new FieldError(registro.CampoDaParticipacao, SessaoDaBancaErrors.ParticipacaoRepetida()),
        .. from registro in _aConferir where registro.ParticipacaoMudou
           select new FieldError(registro.CampoDaParticipacao, SessaoDaBancaErrors.PessoaForaDaSessao()),
        .. DoMomentoDeCadaRegistro(),
        .. DaFaltaDeQuemABancaJaAnalisou(),
        .. from registro in _aConferir where registro.DoMotivo is not null
           select new FieldError(registro.CampoDoMotivo, registro.DoMotivo!),
        .. from registro in _aConferir where registro.SemAlteracao
           select new FieldError(registro.Campo, SessaoDaBancaErrors.PresencaSemAlteracao()),
    ];

    internal bool HaCorrecao => _aConferir.Any(static registro => registro.Corrige);

    internal int Quantidade => _todos.Count;

    internal bool TodosPrimeiros => _todos.All(static registro => registro.Primeiro);

    internal IReadOnlyList<PresencaConferida> Aceitas() => _todos.Count == 0
        ? throw new InvalidOperationException("O pedido sem recusa precisa ter registros.")
        : [.. _todos.Select(static registro => new PresencaConferida(registro.Lida!.ParticipacaoId, registro.Lida.UltimoNumero + 1,
            registro.Pedida.Situacao!.Value, registro.Pedida.MotivoId, registro.Corrige))];

    // Quem já tem registro pode corrigi-lo na sessão que ficou antes do primeiro dia permitido; a tolerância vale também na correção.
    private IEnumerable<FieldError> DoMomentoDeCadaRegistro() =>
    [
        .. from registro in _aConferir where registro.Primeiro && _daSessao.DoRegistroNovo is not null
           select new FieldError(registro.Campo, _daSessao.DoRegistroNovo!),
        .. from registro in _aConferir where registro.Falta && _daSessao.DaFalta is not null
           select new FieldError(registro.CampoDaSituacao, _daSessao.DaFalta!),
    ];

    private IEnumerable<FieldError> DaFaltaDeQuemABancaJaAnalisou() =>
        _aConferir.Where(static registro => registro.Falta).SelectMany(static registro => registro.DaAnaliseJaFeita());

    // A justificativa só sobra quando todos os registros são o primeiro da pessoa. Se algum ainda não pode ser comparado, não se sabe.
    internal static IEnumerable<FieldError> DaJustificativa(IEnumerable<ConferenciaDasPresencas> conferencias, bool informada, bool pedidoInteiro = true)
    {
        ConferenciaDasPresencas[] todas = [.. conferencias];
        if (!informada && todas.Any(static conferencia => conferencia.HaCorrecao))
        {
            yield return new(CampoDaJustificativa, SessaoDaBancaErrors.CorrecaoSemJustificativa());
        }

        if (informada && pedidoInteiro && todas.Any(static conferencia => conferencia.Quantidade > 0) && todas.All(static conferencia => conferencia.TodosPrimeiros))
        {
            yield return new(CampoDaJustificativa, SessaoDaBancaErrors.JustificativaSemCorrecao());
        }
    }

    private static DomainError? RecusaDoMotivo(PresencaPedida pedida, IReadOnlyCollection<Guid> motivosDaFalta) =>
        (pedida.Situacao, pedida.MotivoId) switch
        {
            (SituacaoDaPresenca.Falta, null) => SessaoDaBancaErrors.FaltaSemMotivo(),
            (SituacaoDaPresenca.Falta, { } motivoId) when !motivosDaFalta.Contains(motivoId) => SessaoDaBancaErrors.MotivoForaDoEdital(),
            (SituacaoDaPresenca.Presente, not null) => SessaoDaBancaErrors.MotivoNaPresenca(),
            _ => null,
        };

    private sealed record RegistroNoPedido(int Posicao, PresencaPedida Pedida, PresencaDaParticipacao? Lida, DomainError? DoMotivo, bool Repetido)
    {
        internal string Campo => $"registros[{Posicao}]";

        internal string CampoDaParticipacao => $"{Campo}.participacaoId";

        internal string CampoDoMotivo => $"{Campo}.motivoId";

        internal string CampoDaSituacao => $"{Campo}.situacao";

        internal bool Falta => Pedida.Situacao == SituacaoDaPresenca.Falta;

        internal bool ParticipacaoMudou => Pedida.ParticipacaoId is not null && Lida is null;

        internal bool Primeiro => Lida is { Vigente: null };

        internal IEnumerable<FieldError> DaAnaliseJaFeita()
        {
            if (Lida is { TemVotoVigente: true })
            {
                yield return new(CampoDaSituacao, AvaliacaoDaConvocacaoErrors.JaTemVoto());
            }

            if (Lida is { TemParecerVigente: true })
            {
                yield return new(CampoDaSituacao, AvaliacaoDaConvocacaoErrors.JaConcluidaNaFalta());
            }
        }

        internal bool SemAlteracao => DoMotivo is null && Lida?.Vigente is { } vigente
            && vigente.Situacao == Pedida.Situacao && vigente.MotivoId == Pedida.MotivoId;

        // Muda a situação, ou só o motivo da falta, quando ele é aceito.
        internal bool Corrige => Pedida.Situacao is { } situacao && Lida?.Vigente is { } vigente
            && (vigente.Situacao != situacao || (DoMotivo is null && vigente.MotivoId != Pedida.MotivoId));
    }
}
