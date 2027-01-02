namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComposicaoDaBanca
{
    private readonly DesignacoesDaBanca _designacoes;
    private readonly SubstituicoesDaBanca _substituicoes;

    public Guid BancaId { get; }
    public IReadOnlyList<DesignacaoNaBanca> Designacoes => _designacoes.Itens;
    public IReadOnlyList<SubstituicaoNaBanca> Substituicoes => _substituicoes.Itens;

    public ComposicaoDaBanca(Guid bancaId, IEnumerable<DesignacaoNaBanca> designacoes,
        IEnumerable<SubstituicaoNaBanca> substituicoes)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        BancaId = bancaId;
        _designacoes = new(designacoes);
        _substituicoes = new(substituicoes, _designacoes.Itens, bancaId);
        if (_designacoes.Itens.Any(d => d.BancaId != bancaId) || _substituicoes.Itens.Any(s => s.BancaId != bancaId))
        {
            throw new ArgumentException("As designações e substituições devem pertencer à banca.", nameof(bancaId));
        }
    }

    public IReadOnlyList<FieldError> ConferirInclusao(PessoaDaBanca? pessoa, TitularidadeNaBanca? titularidade,
        FuncaoNaBanca? funcao, DateTimeOffset? inicio, DateTimeOffset? fim) =>
        _designacoes.Conferir(pessoa, titularidade, funcao, inicio, fim);

    public Result<DesignacaoNaBanca> Incluir(PessoaDaBanca pessoa, TitularidadeNaBanca titularidade,
        FuncaoNaBanca funcao, DateTimeOffset inicio, DateTimeOffset? fim) =>
        _designacoes.Incluir(BancaId, pessoa, titularidade, funcao, inicio, fim);

    public Result<DesignacaoNaBanca> Retirar(Guid designacaoId) => _designacoes.Retirar(designacaoId);

    public Result Revogar(Guid designacaoId, PessoaDaBanca autora, DateTimeOffset instante)
    {
        Result resultado = _designacoes.Revogar(designacaoId, autora, instante);
        if (resultado.IsFailure) { return resultado; }
        _substituicoes.EncerrarDaDesignacao(designacaoId, instante);
        return Result.Success();
    }

    internal Result<PeriodoDaSubstituicao> ConferirSubstituicao(Guid substituidaId, Guid substitutaId,
        DateTimeOffset inicio, DateTimeOffset fim, string? motivo, AtuacaoEmBancaParalela.Contexto? atuacoes) =>
        _substituicoes.Conferir(substituidaId, substitutaId, inicio, fim, motivo, atuacoes);

    internal List<FieldError> ConferirSubstituida(Guid id) => _substituicoes.ConferirSubstituida(id);

    internal Result<PeriodoDaSubstituicao> ConferirSubstitutaAvulsa(Guid id, DesignacaoNaBanca substituta,
        (DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo) pedido, AtuacaoEmBancaParalela.Contexto? atuacoes) =>
        _substituicoes.ConferirSubstitutaAvulsa(id, substituta, pedido, atuacoes);

    public Result<SubstituicaoNaBanca> RegistrarSubstituicao(Guid substituidaId, Guid substitutaId,
        PeriodoDaSubstituicao periodo, PessoaDaBanca autora, TextoSensivelCifrado motivoCifrado, DateTimeOffset instanteDoAto) =>
        _substituicoes.Registrar(substituidaId, substitutaId, periodo, autora, motivoCifrado, instanteDoAto);

    internal IReadOnlyList<DesignacaoNaBanca> EmMontagem => _designacoes.EmMontagem;

    internal IReadOnlyList<DesignacaoNaBanca> ConjuntoEm(DateTimeOffset instante) => _designacoes.Conjunto(instante);

    internal IEnumerable<DateTimeOffset> LimitesApos(DateTimeOffset instante) =>
        Designacoes.SelectMany(static d => new DateTimeOffset?[] { d.VigenteDe, d.VigenteAte, d.DesignadaEm, d.RevogadaEm })
            .Concat(Substituicoes.SelectMany(static s => new DateTimeOffset?[] { s.IniciadaEm, s.EncerradaEm }))
            .Where(limite => limite.HasValue && limite.Value > instante).Select(static limite => limite!.Value)
            .Distinct().Order();

    /// <summary>
    /// Copia para outra banca as pessoas que compõem esta no instante, em montagem ou já designadas, com a mesma função e o mesmo período.
    /// As cópias ficam em montagem: cada banca é confirmada à parte.
    /// </summary>
    internal IReadOnlyList<DesignacaoNaBanca> CopiarPara(Guid outraBancaId, DateTimeOffset instante) =>
        [.. ConjuntoEm(instante).Select(designacao => DesignacaoNaBanca.Criar(outraBancaId, designacao.Pessoa, designacao.Titularidade,
            designacao.FuncaoNaBanca, designacao.VigenteDe, designacao.VigenteAte))];

    /// <summary>
    /// Se a banca pode receber convocados no instante: tem quem atue pelos titulares que o edital exige e, quando exigida, quem
    /// exerça a presidência. O substituto em exercício conta pelo lugar de quem ele substitui; a designação que ainda vai
    /// começar não conta. Sem composição declarada, basta um lugar atendido.
    /// </summary>
    internal bool ProntaParaReceberConvocados(ComposicaoDeclarada? declarada, DateTimeOffset instante) =>
        OQueFaltaParaReceber(declarada, instante) is null;

    internal FaltaNaBanca? OQueFaltaParaReceber(ComposicaoDeclarada? declarada, DateTimeOffset instante)
    {
        LugaresDaBanca lugares = LugaresDaBanca.Em(this, instante);
        bool temPresidencia = lugares.LugarDeQuemExerceAPresidencia is not null;

        // O lugar da presidência está atendido enquanto alguém a exerce, seja a titular, seja o vice em exercício.
        int atendidos = lugares.ComQuemVote.Count(static lugar => lugar.FuncaoDoVoto != FuncaoNaBanca.Presidencia) + (temPresidencia ? 1 : 0);
        FaltaNaBanca? falta = declarada?.OQueFalta(atendidos, temPresidencia);
        return atendidos == 0 ? new(Math.Max(1, falta?.Titulares ?? 0), falta?.Presidencia ?? false) : falta;
    }

    internal IReadOnlyList<TrechoComFaltaNaBanca> FaltasDurante(ComposicaoDeclarada? declarada, DateTimeOffset inicio, DateTimeOffset fim)
    {
        List<TrechoComFaltaNaBanca> faltas = [];
        DateTimeOffset[] limites = LimitesApos(inicio).Where(ponto => ponto < fim).Prepend(inicio).Append(fim).ToArray();
        for (int indice = 0; indice < limites.Length - 1 && limites[indice] < fim; indice++)
        {
            FaltaNaBanca? falta = OQueFaltaParaReceber(declarada, limites[indice]);
            if (falta is null) { continue; }
            if (faltas.Count > 0 && faltas[^1].Fim == limites[indice] && faltas[^1].Falta == falta)
                faltas[^1] = faltas[^1] with { Fim = limites[indice + 1] };
            else { faltas.Add(new(limites[indice], limites[indice + 1], falta)); }
        }
        return faltas;
    }

    /// <summary>
    /// As designações em exercício no instante, com a função que cada uma exerce: a presidência, a vice-presidência e os demais, em ordem
    /// alfabética; quem não tem nome gravado vem por último na função. Quem está em exercício é decidido por quem chama.
    /// </summary>
    internal IReadOnlyList<IntegranteEmExercicio> IntegrantesEmExercicio(IReadOnlyList<DesignacaoNaBanca> emExercicio, DateTimeOffset instante) =>
    [
        .. emExercicio
            .Select(designacao => new IntegranteEmExercicio(designacao.Id, designacao.Pessoa.Nome, FuncaoExercida(designacao, instante)))
            .OrderBy(static integrante => integrante.Funcao)
            .ThenBy(static integrante => integrante.Nome is null)
            .ThenBy(static integrante => OrdemAlfabetica.Chave(integrante.Nome ?? string.Empty), StringComparer.Ordinal)
            .ThenBy(static integrante => integrante.DesignacaoId),
    ];

    // Quem substitui exerce a função de quem é substituído.
    private FuncaoNaBanca FuncaoExercida(DesignacaoNaBanca designacao, DateTimeOffset instante)
    {
        IEnumerable<Guid> substituidas = Substituicoes.Where(SubstituicaoNaBanca.EmCursoNoInstante(instante).Compile())
            .Where(substituicao => substituicao.DesignacaoSubstitutaId == designacao.Id)
            .Select(static substituicao => substituicao.DesignacaoSubstituidaId);
        return Designacoes.Where(substituida => substituidas.Contains(substituida.Id))
            .Select(static substituida => substituida.FuncaoNaBanca).DefaultIfEmpty(designacao.FuncaoNaBanca).Min();
    }

    internal IReadOnlyList<FieldError> ConferirConfirmacao(FatosDaConfirmacao fatos, DateTimeOffset instante) =>
        ConferenciaDaConfirmacao.Erros(_designacoes, fatos, instante);

    /// <summary>Designa, no mesmo instante e pela mesma portaria e versão, todas as linhas em montagem.</summary>
    internal void Confirmar(Guid versaoConfiguracaoId, PessoaDaBanca autora, DateTimeOffset instante)
    {
        foreach (DesignacaoNaBanca linha in _designacoes.EmMontagem) { linha.Designar(linha.PortariaId!.Value, versaoConfiguracaoId, autora, instante); }
    }

    /// <summary>Inclui como suplente, já designada, a pessoa que só constava na portaria geral, pelo período da substituição.</summary>
    internal Result<DesignacaoNaBanca> IncluirSuplenteDaPortaria(PessoaDaBanca pessoa, PeriodoDaSubstituicao periodo,
        (Guid PortariaId, Guid VersaoConfiguracaoId) ato, (PessoaDaBanca Autora, DateTimeOffset Instante) autoria)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        Result<DesignacaoNaBanca> incluida = _designacoes.Incluir(BancaId, pessoa, TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, periodo.Inicio, periodo.Fim);
        incluida.Value?.Designar(ato.PortariaId, ato.VersaoConfiguracaoId, autoria.Autora, autoria.Instante);
        return incluida;
    }

    public Result AnteciparFimDaSubstituicao(Guid substituicaoId, DateTimeOffset instante) =>
        _substituicoes.AnteciparFimDaSubstituicao(substituicaoId, instante);
}
