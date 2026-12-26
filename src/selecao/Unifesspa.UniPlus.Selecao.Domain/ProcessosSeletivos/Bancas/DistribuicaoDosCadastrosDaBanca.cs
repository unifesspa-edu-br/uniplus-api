namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Declaração opcional da distribuição de cadastros entre os avaliadores.</summary>
public sealed record DistribuicaoDosCadastrosDaBanca
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    private DistribuicaoDosCadastrosDaBanca(int? limiteDeCadastrosPorAvaliador, FormaDeAtribuicaoAosAvaliadores? formaDeAtribuicaoAosAvaliadores, CriterioDeAtribuicaoDoRecurso? criterioDeAtribuicaoDoRecurso) =>
        (LimiteDeCadastrosPorAvaliador, FormaDeAtribuicaoAosAvaliadores, CriterioDeAtribuicaoDoRecurso) = (limiteDeCadastrosPorAvaliador, formaDeAtribuicaoAosAvaliadores, criterioDeAtribuicaoDoRecurso);

    public static DistribuicaoDosCadastrosDaBanca NaoDeclarada => new(null, null, null);

    public int? LimiteDeCadastrosPorAvaliador { get; }

    public FormaDeAtribuicaoAosAvaliadores? FormaDeAtribuicaoAosAvaliadores { get; }

    /// <summary>A recusa quando quem avalia não escolhe os cadastros, inclusive na banca que não declara a forma de atribuição.</summary>
    public DomainError? RecusaDaFormaAoAssumir() =>
        FormaDeAtribuicaoAosAvaliadores == Enums.FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador
            ? null : AvaliacaoDaConvocacaoErrors.BancaNaoPermiteAssumir();

    /// <summary>A recusa quando mais um cadastro passaria do limite por avaliador. A banca que não declara o limite nunca recusa.</summary>
    public DomainError? RecusaDoLimiteAoAssumir(int cadastrosEmAnalise) =>
        LimiteDeCadastrosPorAvaliador is { } limite && cadastrosEmAnalise >= limite
            ? AvaliacaoDaConvocacaoErrors.LimiteAtingidoAoAssumir(limite) : null;

    /// <summary>
    /// A recusa quando os cadastros a entrar, somados aos que a pessoa já tem, passariam do limite por avaliador.
    /// <paramref name="dosQueEntram"/> traz, para cada cadastro a entrar, a distribuição da versão que a chamada dele segue: entre versões
    /// com limites diferentes vale o menor, e sem limite declarado em nenhuma nunca há recusa.
    /// </summary>
    public static DomainError? RecusaDoLimiteAoAtribuir(IReadOnlyCollection<DistribuicaoDosCadastrosDaBanca> dosQueEntram, int cadastrosEmAnalise)
    {
        ArgumentNullException.ThrowIfNull(dosQueEntram);
        return dosQueEntram.Min(static distribuicao => distribuicao.LimiteDeCadastrosPorAvaliador) is { } limite &&
            cadastrosEmAnalise + dosQueEntram.Count > limite
                ? AvaliacaoDaConvocacaoErrors.LimiteAtingidoAoAtribuir(limite) : null;
    }

    public CriterioDeAtribuicaoDoRecurso? CriterioDeAtribuicaoDoRecurso { get; }

    internal DistribuicaoDosCadastrosDaBanca ComCriterioDeAtribuicaoDoRecurso(CriterioDeAtribuicaoDoRecurso? criterio) =>
        new(LimiteDeCadastrosPorAvaliador, FormaDeAtribuicaoAosAvaliadores, criterio);

    /// <summary>
    /// Confere as declarações independentes e reúne as recusas na ordem dos campos. <paramref name="banca"/> é como as
    /// mensagens citam a banca.
    /// </summary>
    public static Result<DistribuicaoDosCadastrosDaBanca> Criar(decimal? limite, string? forma, string banca, string? criterio = null)
    {
        List<FieldError> erros = [];
        ConferirLimite(limite, banca, erros);
        FormaDeAtribuicaoAosAvaliadores? conhecida = ConferirForma(forma, banca, erros);
        CriterioDeAtribuicaoDoRecurso? criterioConhecido = ConferirCriterio(criterio, banca, erros);
        return erros.Count > 0
            ? Result<DistribuicaoDosCadastrosDaBanca>.ValidationFailure(erros)
            : Result<DistribuicaoDosCadastrosDaBanca>.Success(new(limite.HasValue ? (int)limite.Value : null, conhecida, criterioConhecido));
    }

    private static void ConferirLimite(decimal? limite, string banca, List<FieldError> erros)
    {
        if (limite is <= 0 or > int.MaxValue || (limite.HasValue && decimal.Truncate(limite.Value) != limite.Value))
        {
            erros.Add(new("limiteDeCadastrosPorAvaliador", new DomainError(BancaErrorCodes.LimiteDeCadastrosInvalido, $"O limite de cadastros \"{limite!.Value.ToString(Pt)}\" informado na banca \"{banca}\" não é aceito. Informe um número inteiro maior que zero.")));
        }
    }

    private const int LimiteDaCitacao = 60;

    private static FormaDeAtribuicaoAosAvaliadores? ConferirForma(string? forma, string banca, List<FieldError> erros)
    {
        if (forma is null)
        {
            return null;
        }

        if (CatalogoDe<FormaDeAtribuicaoAosAvaliadores>.TentarObter(forma, out FormaDeAtribuicaoAosAvaliadores valor))
        {
            return valor;
        }

        erros.Add(new("formaDeAtribuicaoAosAvaliadores", new DomainError(BancaErrorCodes.FormaDeAtribuicaoInvalida, $"A forma de atribuição \"{Resumida(forma)}\" informada na banca \"{banca}\" não é aceita. Use automática, manual ou escolha pelo avaliador.")));
        return null;
    }

    private static CriterioDeAtribuicaoDoRecurso? ConferirCriterio(string? criterio, string banca, List<FieldError> erros)
    {
        if (criterio is null) return null;
        if (CatalogoDe<CriterioDeAtribuicaoDoRecurso>.TentarObter(criterio, out CriterioDeAtribuicaoDoRecurso valor)) return valor;

        erros.Add(new("criterioDeAtribuicaoDoRecurso", new DomainError(BancaErrorCodes.CriterioDeAtribuicaoDoRecursoInvalido, $"O critério de atribuição do recurso informado na banca \"{banca}\" não é aceito. Use quem avaliou, somente outro avaliador ou sem preferência.")));
        return null;
    }

    private static string Resumida(string valor) =>
        valor.Length <= LimiteDaCitacao ? valor : string.Concat(valor.AsSpan(0, LimiteDaCitacao - 1), "…");
}
