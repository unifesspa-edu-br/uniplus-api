namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PortariaDeDesignacao : EntityBase
{
    public const int NumeroMaximoDeCaracteres = 60;
    public Guid ProcessoSeletivoId { get; private set; }
    public string Numero { get; private set; } = null!;

    /// <summary>Vazia somente nas portarias gravadas apenas com o número.</summary>
    public DateOnly? Data { get; private set; }

    public IReadOnlyCollection<AnaliseDaPortaria> Analises => _analises.AsReadOnly();
    public IReadOnlyCollection<PessoaDaPortaria> Pessoas => _pessoas.AsReadOnly();

    private readonly List<AnaliseDaPortaria> _analises = [];
    private readonly List<PessoaDaPortaria> _pessoas = [];

    private PortariaDeDesignacao() { }

    public static Result<PortariaDeDesignacao> Cadastrar(Guid processoSeletivoId, DadosDaPortaria dados, DateOnly hoje)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(dados);
        Result<string> numero = dados.Conferir(hoje, NormalizarNumero(dados.Numero));
        if (numero.IsFailure)
        {
            return Result<PortariaDeDesignacao>.ValidationFailure(numero.Errors);
        }

        PortariaDeDesignacao portaria = new() { ProcessoSeletivoId = processoSeletivoId, Numero = numero.Value!, Data = dados.Data };
        portaria.DefinirAnalises(dados.Analises);
        return Result<PortariaDeDesignacao>.Success(portaria);
    }

    /// <summary>Substitui número, data e a lista de análises. A data ainda vazia pode ser preenchida mesmo com os dois já fixados.</summary>
    public Result Alterar(DadosDaPortaria dados, RestricoesDaAlteracao restricoes, DateOnly hoje)
    {
        Result<string> conferida = ConferirDadosDaAlteracao(dados, restricoes, hoje);
        return conferida.IsFailure ? Result.ValidationFailure(conferida.Errors) : Aplicar(conferida.Value!, dados, restricoes);
    }

    /// <summary>As recusas da alteração, sem mudar a portaria.</summary>
    public Result ConferirAlteracao(DadosDaPortaria dados, RestricoesDaAlteracao restricoes, DateOnly hoje)
    {
        Result<string> conferida = ConferirDadosDaAlteracao(dados, restricoes, hoje);
        return conferida.IsFailure ? Result.ValidationFailure(conferida.Errors) : Result.Success();
    }

    private Result<string> ConferirDadosDaAlteracao(DadosDaPortaria dados, RestricoesDaAlteracao restricoes, DateOnly hoje)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(restricoes);
        Result<string> numero = NormalizarNumero(dados.Numero);
        Result<string> dadosConferidos = dados.Conferir(hoje, numero);
        List<FieldError> erros = [.. dadosConferidos.Errors, .. RecusasDaAlteracao(numero.Value, dados, restricoes, dadosConferidos.Errors)];
        return erros.Count > 0 ? Result<string>.ValidationFailure(erros) : numero;
    }

    /// <summary>Leva o vínculo com as análises, e as pessoas delas, às bancas que as identificam na versão nova.</summary>
    public void PassarParaAsAnalises(IReadOnlyList<Guid> analises, IReadOnlyDictionary<Guid, Guid> substitutas)
    {
        ArgumentNullException.ThrowIfNull(analises);
        ArgumentNullException.ThrowIfNull(substitutas);
        MoverPessoas(substitutas, analises);
        DefinirAnalises(analises);
    }

    public Result<PessoaDaPortaria> Incluir(InclusaoNaPortaria inclusao)
    {
        ArgumentNullException.ThrowIfNull(inclusao);
        if (!AplicaSeA(inclusao.AnaliseId))
        {
            return Result<PessoaDaPortaria>.Failure(PortariaErrors.NaoSeAplicaAAnalise());
        }

        PessoaDaPortaria? atual = _pessoas.Find(p => p.Pessoa.EhAMesmaPessoaQue(inclusao.Pessoa));
        if (Consta(inclusao.Pessoa))
        {
            return Result<PessoaDaPortaria>.Failure(PortariaErrors.PessoaJaConsta());
        }

        return Result<PessoaDaPortaria>.Success(Gravar(atual, inclusao));
    }

    /// <summary>Marca a retirada de quem já foi designado; o registro permanece.</summary>
    public Result Retirar(Guid pessoaId, PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(autora);
        Result<PessoaDaPortaria> pessoa = ObterAtiva(pessoaId);
        if (pessoa.IsFailure)
        {
            return Result.Failure(pessoa.Error!);
        }

        pessoa.Value!.Retirar(autora, instante);
        return Result.Success();
    }

    /// <summary>Apaga o registro de quem nunca foi designado.</summary>
    public Result<PessoaDaPortaria> Remover(Guid pessoaId)
    {
        Result<PessoaDaPortaria> pessoa = ObterAtiva(pessoaId);
        if (pessoa.IsSuccess)
        {
            _pessoas.Remove(pessoa.Value!);
        }

        return pessoa;
    }

    public Result TrocarTermo(Guid pessoaId, Guid termoId, TermoAssinadoDaBanca? atual)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(termoId, Guid.Empty);
        Result<PessoaDaPortaria> pessoa = ObterAtiva(pessoaId);
        if (pessoa.IsFailure)
        {
            return Result.Failure(pessoa.Error!);
        }

        if (atual is { PodeSerSubstituido: false })
        {
            return Result.Failure(PortariaErrors.TermoNaoSubstituivel());
        }

        pessoa.Value!.TrocarTermo(termoId);
        return Result.Success();
    }

    /// <summary>
    /// Se a pessoa pode ser escolhida para uma banca da análise: consta na portaria, não foi retirada, a portaria se aplica à análise e o
    /// termo está verificado. As três últimas recusas saem juntas.
    /// </summary>
    public Result<PessoaDaPortaria> ConferirEscolha(Guid pessoaId, Guid? analiseId, TermoAssinadoDaBanca? termo)
    {
        PessoaDaPortaria? pessoa = _pessoas.Find(p => p.Id == pessoaId);
        if (pessoa is null)
        {
            return Result<PessoaDaPortaria>.Failure(PortariaErrors.PessoaNaoEncontrada());
        }

        List<FieldError> erros = [];
        if (pessoa.Retirada) erros.Add(new("pessoaDaPortariaId", PortariaErrors.PessoaRetirada()));
        if (analiseId is Guid analise && !AplicaSeA(analise)) erros.Add(new("pessoaDaPortariaId", PortariaErrors.NaoSeAplicaAAnalise()));
        if (RecusaDoTermo(pessoa, termo) is { } recusa) erros.Add(new("pessoaDaPortariaId", recusa));
        return erros.Count > 0 ? Result<PessoaDaPortaria>.ValidationFailure(erros) : Result<PessoaDaPortaria>.Success(pessoa);
    }

    /// <summary>Por que o termo desta portaria não habilita a pessoa da conta; nulo quando habilita.</summary>
    public DomainError? RecusaDoTermoDe(PessoaDaBanca conta, TermoAssinadoDaBanca? termo)
    {
        ArgumentNullException.ThrowIfNull(conta);
        return _pessoas.Find(p => p.Pessoa.EhAMesmaPessoaQue(conta)) is { } pessoa
            ? RecusaDoTermo(pessoa, termo)
            : PortariaErrors.TermoAusente();
    }

    /// <summary>Se a conta está na portaria e não foi retirada.</summary>
    public bool Consta(PessoaDaBanca pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return _pessoas.Exists(p => !p.Retirada && p.Pessoa.EhAMesmaPessoaQue(pessoa));
    }

    public bool AplicaSeA(Guid analiseId) => _analises.Exists(a => a.AnaliseId == analiseId);

    public static Result<string> NormalizarNumero(string? numero)
    {
        string normalizado = string.Join(' ', (numero ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
        return normalizado.Length is 0 or > NumeroMaximoDeCaracteres || normalizado.Contains('\0', StringComparison.Ordinal)
            ? Result<string>.Failure(PortariaErrors.NumeroInvalido())
            : Result<string>.Success(normalizado);
    }

    private Result Aplicar(string numero, DadosDaPortaria dados, RestricoesDaAlteracao restricoes)
    {
        (Numero, Data) = (numero, dados.Data);
        MoverPessoas(restricoes.AnalisesSubstitutas, dados.Analises);
        DefinirAnalises(dados.Analises);
        return Result.Success();
    }

    private static DomainError? RecusaDoTermo(PessoaDaPortaria pessoa, TermoAssinadoDaBanca? termo)
    {
        if (termo is null || termo.Id != pessoa.TermoId)
        {
            return PortariaErrors.TermoAusente();
        }

        return termo.Situacao switch
        {
            SituacaoDoArquivoDoCandidato.Verificado => null,
            SituacaoDoArquivoDoCandidato.EmVerificacao => PortariaErrors.TermoEmVerificacao(),
            SituacaoDoArquivoDoCandidato.Recusado => PortariaErrors.TermoRecusado(),
            _ => PortariaErrors.TermoAusente(),
        };
    }

    // Número e data fixos só se comparam quando os informados são válidos: o inválido já saiu recusado.
    private List<FieldError> RecusasDaAlteracao(
        string? numero, DadosDaPortaria dados, RestricoesDaAlteracao restricoes, IReadOnlyList<FieldError> errosDosDados)
    {
        List<FieldError> erros = [];
        bool numeroMudou = numero is not null && numero != Numero;
        bool dataMudou = Data is not null && dados.Data != Data && !errosDosDados.Any(e => e.Error.Code == PortariaErrorCodes.DataInvalida);
        if (restricoes.NumeroEDataFixos && (numeroMudou || dataMudou))
        {
            erros.Add(new("numero", PortariaErrors.NumeroEDataNaoMudam()));
        }

        if (_analises.Exists(a => !dados.Analises.Contains(a.AnaliseId) && restricoes.AnalisesEmUso.Contains(a.AnaliseId)))
        {
            erros.Add(new("analises", PortariaErrors.AnaliseEmUso()));
        }

        return erros;
    }

    private void MoverPessoas(IReadOnlyDictionary<Guid, Guid> substitutas, IReadOnlyList<Guid> analises)
    {
        foreach (PessoaDaPortaria pessoa in _pessoas.Where(p => !analises.Contains(p.AnaliseId)))
        {
            if (substitutas.TryGetValue(pessoa.AnaliseId, out Guid nova))
            {
                pessoa.PassarParaAnalise(nova);
            }
        }
    }

    private void DefinirAnalises(IReadOnlyList<Guid> analises)
    {
        _analises.RemoveAll(a => !analises.Contains(a.AnaliseId));
        _analises.AddRange(analises.Where(id => !AplicaSeA(id)).ToList().Select(id => AnaliseDaPortaria.Criar(Id, ProcessoSeletivoId, id)));
    }

    private PessoaDaPortaria Gravar(PessoaDaPortaria? atual, InclusaoNaPortaria inclusao)
    {
        if (atual is not null)
        {
            atual.Incluir(inclusao);
            return atual;
        }

        PessoaDaPortaria nova = PessoaDaPortaria.Criar(Id, ProcessoSeletivoId, inclusao);
        _pessoas.Add(nova);
        return nova;
    }

    private Result<PessoaDaPortaria> ObterAtiva(Guid pessoaId)
    {
        PessoaDaPortaria? pessoa = _pessoas.Find(p => p.Id == pessoaId);
        return pessoa is { Retirada: false }
            ? Result<PessoaDaPortaria>.Success(pessoa)
            : Result<PessoaDaPortaria>.Failure(pessoa is null ? PortariaErrors.PessoaNaoEncontrada() : PortariaErrors.PessoaRetirada());
    }
}
