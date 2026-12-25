namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As votações de uma avaliação, uma de cada vez, com os votos de cada uma. A seguinte só se abre quando a anterior encerra sem
/// chegar a um sentido e a regra manda votar de novo, ou quando a decisão dela é devolvida. A coleção é sempre a
/// completa, com o conteúdo decifrado. Os atos devolvem os registros novos, que quem chama grava.
/// </summary>
public sealed class VotacoesDaAvaliacao
{
    private readonly Guid _avaliacaoId;
    private readonly List<VotoDaAvaliacao> _votos;
    private readonly List<VotacaoDaAvaliacao> _encerradas;
    private readonly HashSet<Guid> _devolvidas;

    /// <param name="avaliacaoId">A avaliação votada.</param>
    /// <param name="votos">Os registros de voto já gravados, em qualquer ordem.</param>
    /// <param name="encerradas">As votações já encerradas.</param>
    /// <param name="devolvidas">Os identificadores das votações encerradas cuja decisão foi devolvida.</param>
    /// <exception cref="ArgumentException">
    /// Há voto ou votação de outra avaliação, número repetido na mesma votação, duas votações com o mesmo número ou devolução de
    /// votação que não está entre as encerradas.
    /// </exception>
    public VotacoesDaAvaliacao(Guid avaliacaoId, IEnumerable<VotoDaAvaliacao> votos, IEnumerable<VotacaoDaAvaliacao> encerradas,
        IEnumerable<Guid> devolvidas)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(avaliacaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(votos);
        ArgumentNullException.ThrowIfNull(encerradas);
        ArgumentNullException.ThrowIfNull(devolvidas);
        _avaliacaoId = avaliacaoId;
        _votos = NaOrdemDaVotacao(avaliacaoId, votos);
        _encerradas = UmaPorNumero(avaliacaoId, encerradas);
        _devolvidas = DentreAsEncerradas(_encerradas, devolvidas);
    }

    /// <summary>As votações encerradas, na ordem do número.</summary>
    public IReadOnlyList<VotacaoDaAvaliacao> Encerradas => [.. _encerradas.OrderBy(static votacao => votacao.Numero)];

    /// <summary>O número da votação aberta ou, quando não há, o da que decidiu a avaliação.</summary>
    /// <remarks>
    /// Só há voto de uma votação quando a anterior encerrou sem sentido ou foi devolvida. A leitura sem bloqueio pode trazer o voto
    /// sem a devolução ou o encerramento que abriu a votação dele, e o voto basta para saber que ela é a que vale.
    /// </remarks>
    public int NumeroAtual => Math.Max(
        _encerradas.MaxBy(static votacao => votacao.Numero) is { } ultima ? NumeroDepoisDe(ultima) : 1,
        _votos.Count > 0 ? _votos[^1].NumeroDaVotacao : 1);

    /// <summary>O número da votação anterior à atual, quando ela terminou sem sentido; a devolvida tinha decidido.</summary>
    public int? AnteriorSemDecisao =>
        _encerradas.Exists(votacao => votacao.Numero == NumeroAtual - 1 && votacao.AbreNovaVotacao) ? NumeroAtual - 1 : null;

    /// <summary>A votação encerrada que decidiu a avaliação e não foi devolvida; nula enquanto há votação aberta.</summary>
    public VotacaoDaAvaliacao? Decisiva => _encerradas.Find(votacao => votacao.Numero == NumeroAtual);

    /// <summary>O sentido da votação que decidiu a avaliação; nulo enquanto há votação aberta.</summary>
    public SentidoDoMotivo? SentidoDaDecisao => Decisiva?.Resultado?.Apuracao.Sentido;

    /// <summary>Quantos votos contam na votação atual.</summary>
    public int VotosRegistrados => VotosDaVotacao.QueContam(DaVotacaoAtual()).Count;

    /// <summary>Quantos votos faltam na votação atual para o quórum da regra; zero quando já o atingiu.</summary>
    public int Faltam(RegraDeDeliberacao regra)
    {
        ArgumentNullException.ThrowIfNull(regra);
        return Math.Max(0, regra.Quorum!.Value - VotosRegistrados);
    }

    /// <param name="temParecerVigente">Se o cadastro tem parecer que vale.</param>
    public SituacaoDaVotacao SituacaoCom(bool temParecerVigente)
    {
        if (SentidoDaDecisao is null) { return SituacaoDaVotacao.Aberta; }
        return temParecerVigente ? SituacaoDaVotacao.Concluida : SituacaoDaVotacao.AguardaParecer;
    }

    /// <summary>O voto da pessoa que conta na votação atual; nulo quando ela não votou.</summary>
    public VotoDaAvaliacao? VotoDe(PessoaDaBanca pessoa) => VotosDaVotacao.Da(DaVotacaoAtual(), pessoa);

    /// <summary>O placar e as observações da votação que decidiu a avaliação; nulo enquanto há votação aberta.</summary>
    public PlacarEObservacoes? PlacarEObservacoesDaDecisao() => Decisiva?.Resultado is { } resultado
        ? PlacarEObservacoes.De(resultado.Apuracao, resultado.Forma,
            [.. VotosDaVotacao.QueContam(DaVotacaoAtual()).Select(static voto => (voto.Sentido!.Value, voto.LerEmClaro().Conteudo.Observacao))])
        : null;

    /// <summary>
    /// As recusas que não dependem do conteúdo do voto nem da situação do cadastro. Cada uma dispensa as seguintes, que dependem
    /// do dado recusado: a votação informada, o lugar da pessoa e o voto já dado por outra pessoa naquele lugar.
    /// </summary>
    public IReadOnlyList<FieldError> RecusasParaVotar(AtuacaoNaVotacao atuacao, int numeroDaVotacao)
    {
        ExigirRegraQueSeConta(atuacao);
        if (!EstaAberta(numeroDaVotacao)) { return [new(null, VotacaoDaBancaErrors.NumeroEncerrado())]; }
        List<VotoDaAvaliacao> votos = DaVotacaoAtual();
        if (VotosDaVotacao.LugarDe(votos, atuacao) is not { } lugar) { return [new(null, VotacaoDaBancaErrors.SemLugar())]; }
        return VotosDaVotacao.ConflitoEm(votos, lugar, atuacao.Pessoa, sentido: null) == ConflitoNoLugar.OutraPessoaJaVotou
            ? [new(null, VotacaoDaBancaErrors.LugarJaVotou())]
            : [];
    }

    /// <summary>Registra o voto, ou devolve juntas todas as recusas: do conteúdo, da situação do cadastro e da votação.</summary>
    public Result<VotoRegistrado> Votar(AtuacaoNaVotacao atuacao, PedidoDeVoto pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        IReadOnlyList<FieldError> doLugar = RecusasParaVotar(atuacao, pedido.NumeroDaVotacao);
        FieldError[] recusas =
        [
            .. pedido.RecusasDoConteudo,
            .. pedido.RecusasDaSituacao,
            .. doLugar,
            .. DaRepeticao(atuacao, pedido, doLugar),
        ];
        return recusas.Length > 0
            ? Result<VotoRegistrado>.ValidationFailure(recusas)
            : Result<VotoRegistrado>.Success(Registrar(atuacao,
                pedido.Voto ?? throw new InvalidOperationException("O pedido sem recusa não trouxe o voto preparado.")));
    }

    /// <summary>As recusas do encerramento, juntas. Sem a votação informada aberta, os votos não se contam.</summary>
    public IReadOnlyList<FieldError> RecusasParaEncerrar(AtuacaoNaVotacao atuacao, PedidoDeEncerramento pedido)
    {
        ExigirRegraQueSeConta(atuacao);
        ArgumentNullException.ThrowIfNull(pedido);
        bool aberta = EstaAberta(pedido.NumeroDaVotacao);
        return
        [
            .. pedido.RecusasDaSituacao,
            .. DoNumero(aberta),
            .. atuacao.RecusasDaBancaIncompleta(),
            .. aberta ? DaContagem(Contar(atuacao)) : [],
        ];
    }

    /// <summary>Encerra a votação aberta a pedido de quem a conduz, ou devolve juntas todas as recusas.</summary>
    public Result<VotacaoDaAvaliacao> Encerrar(AtuacaoNaVotacao atuacao, PedidoDeEncerramento pedido)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        IReadOnlyList<FieldError> recusas = RecusasParaEncerrar(atuacao, pedido);
        return recusas.Count > 0
            ? Result<VotacaoDaAvaliacao>.ValidationFailure(recusas)
            : Result<VotacaoDaAvaliacao>.Success(Fechar(atuacao, Contar(atuacao), atuacao.Pessoa));
    }

    /// <summary>
    /// As recusas do parecer final, juntas: as do pedido, as da situação do cadastro, a da votação e a do motivo pelo sentido apurado,
    /// que só se confere na votação certa e encerrada. A repetição do parecer que vale só se recusa quando nada mais é recusado.
    /// </summary>
    public IReadOnlyList<FieldError> RecusasParaRegistrarParecer(PedidoDeParecerFinal pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        FieldError[] recusas =
        [
            .. pedido.Informado.Recusas(pedido.Motivos),
            .. pedido.RecusasDaSituacao,
            .. DaVotacaoDoParecer(pedido.NumeroDaVotacao),
            .. DoSentidoDoMotivo(pedido),
        ];
        return recusas.Length == 0 && pedido.RepeteOVigente ? [new(null, ParecerDaBancaErrors.Repetido())] : recusas;
    }

    /// <summary>A votação de que o parecer final pode ser registrado, ou juntas todas as recusas.</summary>
    public Result<VotacaoDaAvaliacao> ConferirParecerFinal(PedidoDeParecerFinal pedido)
    {
        IReadOnlyList<FieldError> recusas = RecusasParaRegistrarParecer(pedido);
        if (recusas.Count > 0)
        {
            return Result<VotacaoDaAvaliacao>.ValidationFailure(recusas);
        }

        return pedido.Preparado is null
            ? throw new InvalidOperationException("O pedido sem recusa não trouxe o parecer preparado.")
            : Result<VotacaoDaAvaliacao>.Success(Decisiva!);
    }

    /// <summary>A falta do voto da presidência fica de fora, porque avisá-la antes da tentativa revelaria o empate.</summary>
    public ParticipacaoNaAvaliacao ParticipacaoDe(AtuacaoNaVotacao atuacao, IReadOnlyList<FieldError> recusasDaSituacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        ArgumentNullException.ThrowIfNull(recusasDaSituacao);
        int numero = NumeroAtual;
        return new(
            VotoDe(atuacao.Pessoa),
            [.. recusasDaSituacao, .. RecusasParaVotar(atuacao, numero)],
            [.. RecusasParaEncerrar(atuacao, new(numero, recusasDaSituacao))
                .Where(static recusa => recusa.Error.Code != VotacaoDaBancaErrorCodes.PresidenteSemVoto)],
            [.. recusasDaSituacao, .. DaVotacaoDoParecer(numero)]);
    }

    private static void ExigirRegraQueSeConta(AtuacaoNaVotacao atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        if (!ContagemDosVotos.Atende(atuacao.Regra))
        {
            throw new ArgumentException("A contagem não atende à regra de deliberação da banca.", nameof(atuacao));
        }
    }

    private static List<VotacaoDaAvaliacao> UmaPorNumero(Guid avaliacaoId, IEnumerable<VotacaoDaAvaliacao> encerradas)
    {
        List<VotacaoDaAvaliacao> votacoes = [.. encerradas];
        if (votacoes.Exists(votacao => votacao.AvaliacaoId != avaliacaoId))
        {
            throw new ArgumentException("Há votação de outra avaliação.", nameof(encerradas));
        }

        return votacoes.DistinctBy(static votacao => votacao.Numero).Count() != votacoes.Count
            ? throw new ArgumentException("Há duas votações com o mesmo número.", nameof(encerradas))
            : votacoes;
    }

    private static HashSet<Guid> DentreAsEncerradas(List<VotacaoDaAvaliacao> encerradas, IEnumerable<Guid> devolvidas)
    {
        HashSet<Guid> identificadores = [.. devolvidas];
        return identificadores.IsSubsetOf(encerradas.Select(static votacao => votacao.Id))
            ? identificadores
            : throw new ArgumentException("Há devolução de votação desconhecida.", nameof(devolvidas));
    }

    private static IEnumerable<FieldError> DoNumero(bool aberta) =>
        aberta ? [] : [new(null, VotacaoDaBancaErrors.NumeroEncerrado())];

    private static IEnumerable<FieldError> DaContagem(ResultadoDaContagem contagem) => contagem switch
    {
        FaltamVotos faltam => [new(null, VotacaoDaBancaErrors.FaltamVotos(faltam.Quantidade))],
        FaltaVotoDaPresidencia => [new(null, VotacaoDaBancaErrors.PresidenteSemVoto())],
        _ => [],
    };

    private static List<VotoDaAvaliacao> NaOrdemDaVotacao(Guid avaliacaoId, IEnumerable<VotoDaAvaliacao> votos)
    {
        List<VotoDaAvaliacao> ordenados = [.. votos.OrderBy(static voto => voto.NumeroDaVotacao).ThenBy(static voto => voto.NumeroNaVotacao)];
        if (ordenados.Exists(voto => voto.AvaliacaoId != avaliacaoId))
        {
            throw new ArgumentException("Há voto de outra avaliação.", nameof(votos));
        }

        return ordenados.DistinctBy(static voto => (voto.NumeroDaVotacao, voto.NumeroNaVotacao)).Count() != ordenados.Count
            ? throw new ArgumentException("Há número repetido na mesma votação.", nameof(votos))
            : ordenados;
    }

    private int NumeroDepoisDe(VotacaoDaAvaliacao ultima) =>
        _devolvidas.Contains(ultima.Id) ? ultima.Numero + 1 : ultima.NumeroDaSeguinte ?? ultima.Numero;

    // Sem votação encerrada que decida, não há número a comparar.
    private IEnumerable<FieldError> DaVotacaoDoParecer(int numero)
    {
        if (Decisiva is null) { return [new(null, VotacaoDaBancaErrors.EmCurso())]; }
        return numero == NumeroAtual ? [] : [new(null, VotacaoDaBancaErrors.NumeroEncerrado())];
    }

    private IEnumerable<FieldError> DoSentidoDoMotivo(PedidoDeParecerFinal pedido) =>
        pedido.NumeroDaVotacao == NumeroAtual && SentidoDaDecisao is { } sentido
            ? pedido.Informado.RecusasPeloSentido(pedido.Motivos, sentido)
            : [];

    private bool EstaAberta(int numero) => numero == NumeroAtual && !_encerradas.Exists(votacao => votacao.Numero == numero);

    private ResultadoDaContagem Contar(AtuacaoNaVotacao atuacao) => VotosDaVotacao.Contar(DaVotacaoAtual(), atuacao);

    private List<VotoDaAvaliacao> DaVotacaoAtual()
    {
        int numero = NumeroAtual;
        return _votos.FindAll(voto => voto.NumeroDaVotacao == numero);
    }

    // A repetição só se confere com o conteúdo aceito e o lugar da pessoa conhecido; a situação do cadastro não a dispensa.
    private IEnumerable<FieldError> DaRepeticao(AtuacaoNaVotacao atuacao, PedidoDeVoto pedido, IReadOnlyList<FieldError> doLugar)
    {
        bool comparavel = pedido.RecusasDoConteudo.Count == 0 && doLugar.Count == 0;
        return comparavel && pedido.Voto is { } voto && Repete(atuacao, voto.EmClaro)
            ? [new FieldError(null, VotacaoDaBancaErrors.VotoRepetido())]
            : [];
    }

    private bool Repete(AtuacaoNaVotacao atuacao, VotoEmClaro novo)
    {
        List<VotoDaAvaliacao> votos = DaVotacaoAtual();
        LugarDeVoto lugar = VotosDaVotacao.LugarDe(votos, atuacao)!;
        return VotosDaVotacao.ConflitoEm(votos, lugar, atuacao.Pessoa, novo.Conteudo.Sentido) == ConflitoNoLugar.MesmoSentidoDoAnterior
            && VotosDaVotacao.Da(votos, atuacao.Pessoa)!.LerEmClaro().TemOMesmoConteudoQue(novo);
    }

    private VotoRegistrado Registrar(AtuacaoNaVotacao atuacao, VotoPreparado voto)
    {
        int numero = NumeroAtual;
        List<VotoDaAvaliacao> dados = DaVotacaoAtual();
        int ultimo = dados.Count == 0 ? 0 : dados[^1].NumeroNaVotacao;
        List<VotoDaAvaliacao> novos =
        [
            .. VotosDaVotacao.RegistrosDoVoto(dados, atuacao, voto.EmClaro.Conteudo.Sentido).Select((novo, posicao) =>
                VotoDaAvaliacao.Criar(_avaliacaoId, numero, ultimo + posicao + 1, novo, novo.Sentido is null ? null : voto)),
        ];
        _votos.AddRange(novos);
        return new(novos, EncerrarComOUltimoVoto(atuacao));
    }

    // A banca com titular por designar não decide: o último voto não a encerra, e quem conduz encerra depois da designação.
    private VotacaoDaAvaliacao? EncerrarComOUltimoVoto(AtuacaoNaVotacao atuacao)
    {
        if (atuacao.Regra.Encerramento != EncerramentoDaVotacao.TodosOsTitulares || atuacao.RecusasDaBancaIncompleta().Any()) { return null; }
        ResultadoDaContagem contagem = Contar(atuacao);
        return contagem is SentidoApurado or ExigeNovaVotacao ? Fechar(atuacao, contagem, encerradaPor: null) : null;
    }

    private VotacaoDaAvaliacao Fechar(AtuacaoNaVotacao atuacao, ResultadoDaContagem contagem, PessoaDaBanca? encerradaPor)
    {
        List<VotoDaAvaliacao> registros = DaVotacaoAtual();
        ResultadoDaVotacao? resultado = ResultadoDaVotacao.De(
            contagem, [.. VotosDaVotacao.QueContam(registros).Select(static voto => voto.Sentido!.Value)]);
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(_avaliacaoId, NumeroAtual, resultado,
            IntegrantesDoEncerramento.De(atuacao.Lugares, registros, atuacao.Instante), encerradaPor, atuacao.Instante);
        _encerradas.Add(votacao);
        return votacao;
    }
}
