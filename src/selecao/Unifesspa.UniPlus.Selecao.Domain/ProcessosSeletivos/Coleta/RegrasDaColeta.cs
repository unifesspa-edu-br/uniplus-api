namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDaColeta
{
    internal static Result<MudancaDaConfiguracao> Planejar(
        ConfiguracaoDeclarada configuracao,
        CodigoDoFormulario codigo, IReadOnlyList<DadoColetado> dadosColetados,
        IReadOnlyList<GrupoColetado>? grupos, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(codigo);

        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario)
            return Result<MudancaDaConfiguracao>.Failure(RegrasDosFormularios.FormularioNaoEncontrado());

        // Sem grupos informados, os do formulário ficam como estão.
        IReadOnlyList<GrupoColetado> gruposFinais = grupos ?? [.. configuracao.Coleta.GruposDo(formulario)];
        Result conferencia = ConferirDadosColetados(configuracao, formulario, dadosColetados, gruposFinais, catalogo);
        return conferencia.IsFailure
            ? Result<MudancaDaConfiguracao>.ValidationFailure(conferencia.Errors)
            : Result<MudancaDaConfiguracao>.Success(PlanejarTroca(configuracao, formulario, dadosColetados, gruposFinais));
    }

    /// <summary>
    /// Sai tudo o que o formulário coletava, itens e campos dos grupos, e entram os itens e os grupos
    /// novos, já vinculados a ele.
    /// </summary>
    internal static MudancaDaConfiguracao PlanejarTroca(
        ConfiguracaoDeclarada configuracao,
        FormularioProcesso formulario,
        IReadOnlyList<DadoColetado> dadosColetados,
        IReadOnlyList<GrupoColetado> grupos)
    {
        MudancaDaConfiguracao mudanca = new()
        {
            Campos = Troca.Substituindo(
                configuracao.Coleta.CamposDo(formulario),
                [.. dadosColetados, .. grupos.SelectMany(static g => g.Subitens)]),
            GruposColetados = Troca.Substituindo(configuracao.Coleta.GruposDo(formulario), grupos),
        };
        VincularAoFormulario(formulario, dadosColetados, grupos);
        return mudanca;
    }

    private static void VincularAoFormulario(
        FormularioProcesso formulario, IReadOnlyList<DadoColetado> dadosColetados, IReadOnlyList<GrupoColetado> grupos)
    {
        foreach (DadoColetado dado in dadosColetados)
        {
            dado.VincularFormulario(formulario);
        }

        foreach (GrupoColetado grupo in grupos)
        {
            grupo.VincularFormulario(formulario);
        }
    }

    internal static Result ConferirDerivacoes(ConfiguracaoDeclarada configuracao, IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        HashSet<string> dosGrupos = new(
            configuracao.Coleta.GruposColetados.SelectMany(static g => g.Subitens.Select(static s => s.DadoCodigo).Append(g.Codigo)), StringComparer.Ordinal);
        return ConferirDerivacoesContraOsGrupos(regrasDerivacao, dosGrupos);
    }

    private static Result ConferirDerivacoesContraOsGrupos(
        IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao, HashSet<string> dosGrupos)
    {
        HashSet<string> codigos = new(StringComparer.Ordinal);
        foreach (ConfiguracaoDerivacaoDado derivacao in regrasDerivacao)
        {
            DomainError? recusa = RecusaDaDerivacao(derivacao, codigos, dosGrupos);
            if (recusa is not null)
            {
                return Result.Failure(recusa);
            }
        }

        return Result.Success();
    }

    private static DomainError? RecusaDaDerivacao(
        ConfiguracaoDerivacaoDado configuracao, HashSet<string> codigos, HashSet<string> dosGrupos)
    {
        return CalculadosPelaOfertaDeVagas.Dados.Contains(configuracao.CodigoDado)
            ? DerivacoesDaOferta.RecusaDeConfiguracao()
            : !codigos.Add(configuracao.CodigoDado)
                ? new DomainError(
                    ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                    "Há dado do candidato com mais de uma configuração de derivação neste processo.")
                : dosGrupos.Contains(configuracao.CodigoDado)
                    ? new DomainError(
                        ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                        "O código do dado do candidato já é de um grupo repetível ou de um campo de grupo do processo.")
                    : null;
    }

    internal static Result<PlanoDaRecopiaDoCatalogo> PlanejarRecopia(
        ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> catalogo, IReadOnlySet<string> dadosJaColetados,
        IReadOnlySet<DadoColetado>? ignorados = null)
    {
        IReadOnlyList<RecusaDaCopiaDoItem> recusas = ConferirCopiasDoCatalogo(configuracao, catalogo, dadosJaColetados, ignorados);
        if (recusas.Count > 0)
        {
            return Result<PlanoDaRecopiaDoCatalogo>.ValidationFailure([.. recusas.Select(static r => r.Erro)]);
        }

        return Result<PlanoDaRecopiaDoCatalogo>.Success(new PlanoDaRecopiaDoCatalogo(
            [.. configuracao.Coleta.Campos
                .Where(item => !(ignorados?.Contains(item) ?? false) && catalogo.ContainsKey(item.DadoCodigo))
                .Select(item => (item, catalogo[item.DadoCodigo], dadosJaColetados.Contains(item.DadoCodigo)))]));
    }

    /// <summary>
    /// Confere, sem mudar o processo, a cópia que cada item e cada campo de grupo tirou do catálogo
    /// — formato e classificação de proteção — e devolve a recusa de cada um com o item de origem,
    /// para quem chama dizer onde ele está. O dado que alguma versão publicada já coletou não é
    /// conferido: a retificação não troca os eixos dele. Acumula todas as recusas (ADR-0125).
    /// </summary>
    /// <param name="catalogo">A cópia que o catálogo de hoje tem de cada dado, por código.</param>
    /// <param name="dadosJaColetados">Os dados que alguma versão publicada coletou, por código ordinal.</param>
    public static IReadOnlyList<RecusaDaCopiaDoItem> ConferirCopiasDoCatalogo(
        ConfiguracaoDeclarada configuracao,
        IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> catalogo, IReadOnlySet<string> dadosJaColetados,
        IReadOnlySet<DadoColetado>? ignorados = null)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(dadosJaColetados);

        return [.. RecusasDasCopias(configuracao.Coleta.Campos.Where(item => !(ignorados?.Contains(item) ?? false)), catalogo, dadosJaColetados)];
    }

    internal static IEnumerable<RecusaDaCopiaDoItem> RecusasDasCopias(
        IEnumerable<DadoColetado> itens, IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> catalogo, IReadOnlySet<string> dadosJaColetados)
    {
        foreach (DadoColetado item in itens)
        {
            if (dadosJaColetados.Contains(item.DadoCodigo) || !catalogo.TryGetValue(item.DadoCodigo, out CopiaDoItemNoCatalogo? copia))
                continue;
            foreach (FieldError erro in item.ConferirCopiaDoCatalogo(copia).Errors)
                yield return new RecusaDaCopiaDoItem(item, erro);
        }
    }

    /// <summary>
    /// Confere os itens e os grupos que o formulário passa a coletar, sem mutar o processo: o teto,
    /// o grafo, as citações, o código e o produtor únicos e as seções.
    /// </summary>
    internal static Result ConferirDadosColetados(
        ConfiguracaoDeclarada configuracao,
        FormularioProcesso formulario, IReadOnlyList<DadoColetado> dadosColetados, IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        Result forma = ConferirForma(configuracao, formulario, dadosColetados, grupos);
        if (forma.IsFailure) return forma;
        Result citacoes = ConferirCitacoes(configuracao, formulario, dadosColetados, grupos, catalogo);
        if (citacoes.IsFailure) return citacoes;
        UnicidadeEntreFormularios unicidade = new(configuracao, formulario, dadosColetados, grupos);
        Result codigos = unicidade.ConferirCodigos();
        if (codigos.IsFailure) return codigos;
        Result produtores = unicidade.ConferirProdutor();
        if (produtores.IsFailure) return produtores;
        IReadOnlyList<FieldError> foraDasSecoes = EstruturaFormulario.ValidarItens(
            formulario.Estrutura, CitacoesDosFormularios.ParaEstrutura(dadosColetados, grupos), secaoObrigatoria: false);
        return foraDasSecoes.Count > 0 ? Result.ValidationFailure(foraDasSecoes) : Result.Success();
    }

    private static Result ConferirForma(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos)
    {
        if (FormaDoItem.ValidarQuantidade(CitacoesDosFormularios.QuantidadeNoTeto(dados.Count, grupos)) is [var excesso, ..])
            return Result.ValidationFailure([excesso]);
        if (Impedimento.ConferirDeclaracao(configuracao.Estrutura(formulario.Declarado), dados.Select(static f => f.Impedimento)) is { Count: > 0 } foraDaInscricao)
            return Result.ValidationFailure(foraDaInscricao);
        return Result.Success();
    }

    private static Result ConferirCitacoes(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<DadoColetado> dados,
        IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo)
    {
        IReadOnlyList<FieldError> fase = ConferenciaDaFaseDosDadosCalculados.Conferir(
            ConhecimentoDosDados.Da(configuracao, catalogo), ColetaDoFormulario.DosItens(formulario.Declarado, dados, grupos));
        if (fase.Count > 0) return Result.ValidationFailure(fase);
        Result grafo = ConferirGrafo(configuracao, formulario, dados, grupos, catalogo);
        if (grafo.IsFailure) return grafo;
        return CitacoesDosFormularios.CitacaoQueFicariaOrfa(configuracao, formulario, dados, catalogo) is { } orfa
            ? Result.Failure(orfa) : Result.Success();
    }

    private static Result ConferirGrafo(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<DadoColetado> dados,
        IReadOnlyList<GrupoColetado> grupos, CatalogoDosDadosCitados catalogo)
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = CitacoesDosFormularios.DependenciasDasDerivacoes(configuracao, catalogo);
        HashSet<string> citaveis = CitacoesDosFormularios.CitaveisComOsDadosCalculados(configuracao, formulario.Declarado, catalogo, derivacoes);
        return CitacoesDosFormularios.ValidarGrafoDeDados(formulario.Paginas, dados, grupos, citaveis,
            derivacoes) is { } erro ? Result.Failure(erro) : Result.Success();
    }
}
