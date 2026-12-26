namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Os formulários do processo prontos para o avaliador: a definição, a oferta de valores de cada
/// campo, os valores selecionáveis com a descrição de cada um e a apresentação dos dados que as
/// regras citam e nenhum formulário do processo pergunta.
/// </summary>
public sealed record DefinicaoAvaliavel(
    DefinicaoFormulario Definicao,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Ofertas,
    IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> ValoresSelecionaveis,
    IReadOnlyDictionary<string, ApresentacaoDoDado> ApresentacaoDosPressupostos);

/// <summary>
/// Monta a definição avaliável dos formulários do processo, a mesma para a pré-visualização e para o
/// formulário que se publica (ADR-0139): os formulários, os itens, os grupos e os termos, as derivações
/// conferidas contra o domínio em que contribuem, os agregados sobre os grupos e a oferta de valores.
/// </summary>
public static class DefinicaoAvaliavelDoProcesso
{
    /// <summary>
    /// A definição da configuração viva, com o catálogo vivo. O
    /// campo que o catálogo deixou de aceitar é recusado antes, como na publicação.
    /// </summary>
    public static Result<DefinicaoAvaliavel> DaConfiguracaoViva(ProcessoSeletivo processo, IReadOnlyCollection<DadoCandidatoView> catalogo, IReadOnlyDictionary<string, string>? descricoesDasModalidades = null)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);

        Dictionary<string, DadoCandidatoView> porCodigo = catalogo.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        if (ConferenciaDeColetabilidadeDeDados.Conferir(processo, porCodigo) is { IsFailure: true } naoColetavel)
        {
            return Result<DefinicaoAvaliavel>.ValidationFailure(naoColetavel.Errors);
        }

        return ResolverOfertaDaConfiguracaoViva(processo, porCodigo, descricoesDasModalidades);
    }

    private static Result<DefinicaoAvaliavel> ResolverOfertaDaConfiguracaoViva(ProcessoSeletivo processo,
        IReadOnlyDictionary<string, DadoCandidatoView> porCodigo, IReadOnlyDictionary<string, string>? descricoesDasModalidades)
    {
        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> oferta =
            ResolvedorValoresSelecionaveisCongelados.Resolver(processo, porCodigo);
        if (oferta.IsFailure)
        {
            return Result<DefinicaoAvaliavel>.ValidationFailure(oferta.Errors);
        }

        return ComOfertaDaConfiguracaoViva(processo, porCodigo, oferta.Value!, descricoesDasModalidades);
    }

    private static Result<DefinicaoAvaliavel> ComOfertaDaConfiguracaoViva(ProcessoSeletivo processo,
        IReadOnlyDictionary<string, DadoCandidatoView> porCodigo,
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> oferta, IReadOnlyDictionary<string, string>? descricoesDasModalidades)
    {
        Result<IReadOnlyList<DerivacaoDoDado>> derivacoes = Derivacoes(processo, porCodigo, descricoesDasModalidades);
        if (derivacoes.IsFailure)
        {
            return Result<DefinicaoAvaliavel>.ValidationFailure(derivacoes.Errors);
        }

        DefinicaoFormulario definicao = DefinicaoDoProcesso.Montar(
            processo.Formularios, processo.DadosColetados, processo.GruposColetados, processo.TermosExigidos,
            derivacoes.Value!, AgregadosDosGrupos(processo.GruposColetados, porCodigo));

        Result<IReadOnlyDictionary<string, ApresentacaoDoDado>> apresentacao = ApresentarPressupostos(definicao, processo, porCodigo);
        return apresentacao.IsFailure ? Result<DefinicaoAvaliavel>.ValidationFailure(apresentacao.Errors)
            : Result<DefinicaoAvaliavel>.Success(new(definicao, Ofertados(oferta), oferta, apresentacao.Value!));
    }

    private static Result<IReadOnlyDictionary<string, ApresentacaoDoDado>> ApresentarPressupostos(DefinicaoFormulario definicao,
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> porCodigo)
    {
        Dictionary<string, ApresentacaoDoDado> apresentacao = new(StringComparer.Ordinal);
        List<FieldError> recusas = [];
        foreach (string codigo in PressupostosNaoPerguntados(definicao, processo.Formularios, processo.DadosColetados))
        {
            AcrescentarPressuposto(codigo, porCodigo, apresentacao, recusas);
        }

        return recusas.Count > 0 ? Result<IReadOnlyDictionary<string, ApresentacaoDoDado>>.ValidationFailure(recusas)
            : Result<IReadOnlyDictionary<string, ApresentacaoDoDado>>.Success(apresentacao);
    }

    private static void AcrescentarPressuposto(string codigo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo,
        Dictionary<string, ApresentacaoDoDado> apresentacao, List<FieldError> recusas)
    {
        if (catalogo.TryGetValue(codigo, out DadoCandidatoView? dado))
        {
            apresentacao[codigo] = VocabularioDeDados.Apresentacao(dado);
        }
        else
        {
            recusas.Add(PressupostoSemCadastro(codigo));
        }
    }

    private static FieldError PressupostoSemCadastro(string codigo) => new(null, new DomainError(
        "ProcessoSeletivo.PressupostoSemCadastro",
        $"O dado '{codigo}', que as regras de um formulário citam, não está no catálogo de dados do candidato."));

    /// <summary>
    /// A definição da versão congelada, sem o catálogo vivo (ADR-0070): a oferta e os agregados são
    /// os congelados na versão, e cada derivação é conferida contra o que ela própria contribui — a
    /// publicação já conferiu cada contribuição contra o domínio do dado. Com <paramref name="ofertasDeCurso"/>,
    /// as derivações que a oferta de vagas define — a modalidade do candidato — saem só da união das
    /// distribuições dessas ofertas; sem elas, da união de todas, que é o que a apresentação do formulário
    /// e a publicação leem.
    /// </summary>
    public static Result<DefinicaoAvaliavel> DoCongelado(EnvelopeReidratado envelope, IReadOnlyCollection<Guid>? ofertasDeCurso = null)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        ConfiguracaoPublicada configuracaoPublicada = envelope.Configuracao;
        Result<IReadOnlyList<DerivacaoDoDado>> derivacoes = DerivacoesDoCongelado(configuracaoPublicada, ofertasDeCurso);
        return derivacoes.IsFailure ? Result<DefinicaoAvaliavel>.Failure(derivacoes.Error!)
            : MontarDoCongelado(envelope, derivacoes.Value!);
    }

    private static Result<IReadOnlyList<DerivacaoDoDado>> DerivacoesDoCongelado(ConfiguracaoPublicada configuracaoPublicada, IReadOnlyCollection<Guid>? ofertasDeCurso)
    {
        List<DerivacaoDoDado> derivacoes = [];
        foreach (ConfiguracaoDerivacaoDado configuracao in configuracaoPublicada.DerivacoesEfetivas(ofertasDeCurso).OrderBy(static c => c.CodigoDado, StringComparer.Ordinal))
        {
            Result<DerivacaoDoDado> derivacao = configuracao.ParaDerivacaoDoDado(Contribuicoes(configuracao));
            if (derivacao.IsFailure)
            {
                return Result<IReadOnlyList<DerivacaoDoDado>>.Failure(derivacao.Error!);
            }

            derivacoes.Add(derivacao.Value!);
        }

        return Result<IReadOnlyList<DerivacaoDoDado>>.Success(derivacoes);
    }

    private static Result<DefinicaoAvaliavel> MontarDoCongelado(EnvelopeReidratado envelope, IReadOnlyList<DerivacaoDoDado> derivacoes)
    {
        ConfiguracaoPublicada configuracaoPublicada = envelope.Configuracao;
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores =
            envelope.DadosDeCatalogo.ValoresSelecionaveisCongelados ?? new Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>(StringComparer.Ordinal);
        DefinicaoFormulario definicao = DefinicaoDoProcesso.Montar(
            configuracaoPublicada.Coleta.Formularios, [.. configuracaoPublicada.Coleta.Itens], configuracaoPublicada.Coleta.GruposColetados, configuracaoPublicada.Coleta.TermosExigidos, derivacoes, envelope.DadosDeCatalogo.AgregadosDosGrupos!);

        return Result<DefinicaoAvaliavel>.Success(
            new DefinicaoAvaliavel(definicao, Ofertados(valores), valores, envelope.DadosDeCatalogo.ApresentacaoDosPressupostos!));
    }

    /// <summary>
    /// Os dados que as regras de algum formulário citam e que nenhum formulário do processo pergunta —
    /// os derivados do sistema, os agregados sobre grupo e o que outra fase produz.
    /// </summary>
    private static IEnumerable<string> PressupostosNaoPerguntados(
        DefinicaoFormulario definicao, IEnumerable<FormularioProcesso> formularios, IEnumerable<DadoColetado> dados)
    {
        HashSet<string> perguntados = new(dados.Select(static f => f.DadoCodigo), StringComparer.Ordinal);
        return formularios
            .SelectMany(f => RecorteDoFormulario.De(definicao, f.Codigo.Valor).Pressupostos)
            .Where(c => !perguntados.Contains(c))
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>Os códigos ofertados por dado, a partir dos valores selecionáveis.</summary>
    public static Dictionary<string, IReadOnlySet<string>> Ofertados(
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores)
    {
        ArgumentNullException.ThrowIfNull(valores);
        return valores
            .Where(static v => v.Value is not null)
            .ToDictionary(
                static v => v.Key,
                static v => (IReadOnlySet<string>)v.Value!.Select(static o => o.Codigo).ToHashSet(StringComparer.Ordinal),
                StringComparer.Ordinal);
    }

    /// <summary>
    /// As derivações do processo, cada uma conferida contra o domínio em que contribui: o dinâmico
    /// do processo, o do catálogo ou, quando o servidor não enumera a fonte, o das próprias regras.
    /// </summary>
    private static Result<IReadOnlyList<DerivacaoDoDado>> Derivacoes(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo, IReadOnlyDictionary<string, string>? descricoesDasModalidades)
    {
        Dictionary<string, DominioDeValores> dominios = VocabularioDeDados.DominiosDinamicos(processo, catalogo.Values, descricoesDasModalidades);
        List<DerivacaoDoDado> derivacoes = [];
        return DerivacoesOrdenadas(processo.Declaracao().DerivacoesEfetivas(), catalogo, dominios, derivacoes);
    }

    private static Result<IReadOnlyList<DerivacaoDoDado>> DerivacoesOrdenadas(
        IEnumerable<ConfiguracaoDerivacaoDado> configuracoes, IReadOnlyDictionary<string, DadoCandidatoView> catalogo,
        IReadOnlyDictionary<string, DominioDeValores> dominios, List<DerivacaoDoDado> derivacoes)
    {
        List<FieldError> recusas = [];
        foreach (ConfiguracaoDerivacaoDado configuracao in configuracoes.OrderBy(static c => c.CodigoDado, StringComparer.Ordinal))
        {
            Result<DerivacaoDoDado> derivacao = configuracao.ParaDerivacaoDoDado(DominioDeContribuicao(configuracao, catalogo, dominios));
            if (derivacao.IsSuccess)
            {
                derivacoes.Add(derivacao.Value!);
            }

            recusas.AddRange(derivacao.Errors.Select(static erro => new FieldError(null, erro.Error)));
        }

        return recusas.Count > 0 ? Result<IReadOnlyList<DerivacaoDoDado>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<DerivacaoDoDado>>.Success(derivacoes);
    }

    private static IReadOnlyCollection<string> DominioDeContribuicao(ConfiguracaoDerivacaoDado configuracao,
        IReadOnlyDictionary<string, DadoCandidatoView> catalogo, IReadOnlyDictionary<string, DominioDeValores> dominios) =>
        catalogo.TryGetValue(configuracao.CodigoDado, out DadoCandidatoView? dado)
            && VocabularioDeDados.DominioDeContribuicao(dado, dominios) is { } doCatalogo ? doCatalogo : Contribuicoes(configuracao);

    /// <summary>Os códigos que as regras da derivação contribuem.</summary>
    private static string[] Contribuicoes(ConfiguracaoDerivacaoDado configuracao) =>
        [.. configuracao.Regras.Select(static r => r.Contribui).OfType<string>().Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// Os agregados do catálogo cujo dado de membro é campo de um grupo do processo — os que a
    /// publicação congela junto dos grupos.
    /// </summary>
    public static IReadOnlyList<DefinicaoAgregado> AgregadosDosGrupos(
        IReadOnlyCollection<GrupoColetado> grupos, IReadOnlyDictionary<string, DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(catalogo);

        Dictionary<string, string> grupoDoCampo = grupos
            .SelectMany(static g => g.Subitens.Select(s => (Campo: s.DadoCodigo, Grupo: g.Codigo)))
            .ToDictionary(static p => p.Campo, static p => p.Grupo, StringComparer.Ordinal);
        return [.. VocabularioDeDados.MembroPorAgregado(catalogo.Values)
            .Where(a => grupoDoCampo.ContainsKey(a.Value) && catalogo.ContainsKey(a.Value))
            .OrderBy(static a => a.Key, StringComparer.Ordinal)
            .Select(a => (Agregado: a.Key, Membro: a.Value, Operacao: AgregadoDeGrupo.OperacaoDoDominio(catalogo[a.Value].DominioValor)))
            .Where(static a => a.Operacao is not null)
            .Select(a => new DefinicaoAgregado(a.Agregado, grupoDoCampo[a.Membro], a.Membro, a.Operacao!.Value))];
    }
}
