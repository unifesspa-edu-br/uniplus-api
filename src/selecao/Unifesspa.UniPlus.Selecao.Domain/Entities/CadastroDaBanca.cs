namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a unidade que cuida das bancas mantém de uma banca sem retificar o edital: nome, local, períodos de trabalho e
/// encerramento. Tem o mesmo identificador da banca. A banca que o edital declara só ganha cadastro quando a unidade muda algo nela.
/// </summary>
public sealed class CadastroDaBanca : EntityBase
{
    public const int MaximoDeCaracteresDoNome = 100;
    public const int MaximoDeCaracteresDoLocal = 300;

    private readonly List<PeriodoDeTrabalhoDaBanca> _periodosDeTrabalho = [];
    private readonly List<AlteracaoDaBanca> _alteracoes = [];

    private CadastroDaBanca() { }

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>O nome da banca; nulo só na banca do edital que foi encerrada sem que a unidade lhe desse nome.</summary>
    public string? Nome { get; private set; }

    public string? Local { get; private set; }

    /// <summary>Quando a unidade cadastrou a banca; nulo na banca que o edital declara.</summary>
    public DateTimeOffset? CadastradaEm { get; private init; }

    public DateTimeOffset? EncerradaEm { get; private set; }

    public string? EncerradaPorEmissor { get; private set; }

    public string? EncerradaPorContaId { get; private set; }

    /// <summary>Os períodos em que a banca trabalha, em ordem de início.</summary>
    public IReadOnlyCollection<PeriodoDeTrabalhoDaBanca> PeriodosDeTrabalho =>
        [.. _periodosDeTrabalho.OrderBy(static periodo => periodo.IniciaEm)];

    /// <summary>As mudanças feitas desde que o cadastro foi lido. As já gravadas não são carregadas com ele.</summary>
    public IReadOnlyCollection<AlteracaoDaBanca> Alteracoes => _alteracoes.AsReadOnly();

    /// <summary>Cadastra a banca que a unidade acrescentou a uma análise.</summary>
    /// <returns>Todas as recusas do nome, do local e dos períodos, ou o cadastro com o registro de quem o fez.</returns>
    /// <exception cref="ArgumentException">A banca é declarada pelo edital ou falta o instante.</exception>
    public static Result<CadastroDaBanca> Cadastrar(IdentidadeDaBanca banca, DadosDoCadastroDaBanca dados, PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(banca);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        if (!banca.EhCadastradaPelaUnidade())
        {
            throw new ArgumentException("A banca é declarada pelo edital.", nameof(banca));
        }

        CadastroDaBanca cadastro = Da(banca, JanelaDeTempo.EmUtc(instante));
        Result conferido = cadastro.Alterar(dados, autora, instante);
        return conferido.IsSuccess ? Result<CadastroDaBanca>.Success(cadastro) : Result<CadastroDaBanca>.ValidationFailure(conferido.Errors);
    }

    /// <summary>Abre o cadastro de uma banca que o edital declara, ainda vazio, para a unidade alterar ou encerrar.</summary>
    /// <exception cref="ArgumentException">A banca foi cadastrada pela unidade.</exception>
    public static CadastroDaBanca AbrirParaDeclarada(IdentidadeDaBanca banca)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return banca.EhCadastradaPelaUnidade()
            ? throw new ArgumentException("A banca já nasce com cadastro.", nameof(banca))
            : Da(banca, cadastradaEm: null);
    }

    public bool EstaEncerrada() => EncerradaEm is not null;

    /// <summary>
    /// Substitui o nome, o local e os períodos pelos informados e registra o que mudou. O pedido que repete o cadastro não muda nada.
    /// </summary>
    /// <returns>A recusa da banca encerrada, sozinha; ou todas as recusas do nome, do local, dos períodos e dos horários de quem integra a banca, sem mudar o cadastro.</returns>
    public Result Alterar(DadosDoCadastroDaBanca dados, PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        if (EstaEncerrada())
        {
            return Result.Failure(CadastroDaBancaErrors.BancaEncerrada());
        }

        Result<DadosConferidosDaBanca> conferidos = DadosConferidosDaBanca.Conferir(dados, HorariosGravados());
        return conferidos.IsSuccess ? Aplicar(conferidos.Value!, autora, instante) : Result.ValidationFailure(conferidos.Errors);
    }

    /// <summary>Encerra a banca, que deixa de aceitar mudança. Quem chama já conferiu que nada ficou pendente nela.</summary>
    /// <returns>A recusa quando a banca já foi encerrada.</returns>
    public Result Encerrar(PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        if (EstaEncerrada())
        {
            return Result.Failure(CadastroDaBancaErrors.BancaEncerrada());
        }

        EncerradaEm = JanelaDeTempo.EmUtc(instante);
        EncerradaPorEmissor = autora.Emissor;
        EncerradaPorContaId = autora.ContaId;
        return Result.Success();
    }

    private PeriodoDeTrabalho[] HorariosGravados() =>
        [.. _periodosDeTrabalho.Select(static periodo => new PeriodoDeTrabalho(periodo.IniciaEm, periodo.TerminaEm))];

    private static CadastroDaBanca Da(IdentidadeDaBanca banca, DateTimeOffset? cadastradaEm)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(banca.ProcessoSeletivoId, Guid.Empty, nameof(banca));
        return new() { Id = banca.Id, ProcessoSeletivoId = banca.ProcessoSeletivoId, CadastradaEm = cadastradaEm };
    }

    private Result Aplicar(DadosConferidosDaBanca novos, PessoaDaBanca autora, DateTimeOffset instante)
    {
        ValorAlterado[] valores =
        [
            new(DadoDaBanca.Nome, Nome, novos.Nome),
            new(DadoDaBanca.Local, Local, novos.Local),
            new(DadoDaBanca.PeriodosDeTrabalho,
                PeriodoConferido.PorExtenso(_periodosDeTrabalho.Select(static periodo => periodo.ComoConferido())), PeriodoConferido.PorExtenso(novos.Periodos)),
        ];
        _alteracoes.AddRange(valores.Where(static valor => valor.Mudou).Select(valor => AlteracaoDaBanca.Registrar(Id, valor, autora, instante)));
        Nome = novos.Nome;
        Local = novos.Local;
        TrocarPeriodos(novos.Periodos);
        return Result.Success();
    }

    // O período repetido continua com a mesma linha: o pedido que não muda nada não grava nada.
    private void TrocarPeriodos(IReadOnlyList<PeriodoConferido> novos)
    {
        _periodosDeTrabalho.RemoveAll(periodo => !novos.Contains(periodo.ComoConferido()));
        PeriodoConferido[] mantidos = [.. _periodosDeTrabalho.Select(static periodo => periodo.ComoConferido())];
        _periodosDeTrabalho.AddRange(novos.Except(mantidos).Select(periodo => PeriodoDeTrabalhoDaBanca.Criar(Id, periodo)));
    }
}
