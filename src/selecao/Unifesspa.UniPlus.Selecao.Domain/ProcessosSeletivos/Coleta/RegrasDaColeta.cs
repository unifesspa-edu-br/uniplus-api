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
    public const string MensagemDeColisao = "O código do cálculo já é usado por um dado ou grupo do formulário. Escolha outro código.";
    private static string CaminhoNoDocumento(int posicao) => $"coleta.calculosDosDados[{posicao}].codigoDoDado";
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

    internal static Result ConferirDerivacoes(ConfiguracaoDeclarada configuracao, IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao, Func<int, string> caminho)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        List<FieldError> recusas = [.. ColisoesDasDerivacoes(configuracao, regrasDerivacao, caminho), .. RecusasDasDerivacoes(regrasDerivacao, caminho)];
        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : Result.Success();
    }

    private static List<FieldError> RecusasDasDerivacoes(IReadOnlyList<ConfiguracaoDerivacaoDado> derivacoes, Func<int, string> caminho)
    {
        HashSet<string> codigos = new(StringComparer.Ordinal);
        List<FieldError> recusas = [];
        for (int i = 0; i < derivacoes.Count; i++)
        {
            if (RecusaDaDerivacao(derivacoes[i].CodigoDado, codigos) is { } recusa)
            {
                recusas.Add(new FieldError(caminho(i), recusa));
            }
        }

        return recusas;
    }

    private static DomainError? RecusaDaDerivacao(string codigo, HashSet<string> codigos)
    {
        if (CalculadosPelaOfertaDeVagas.Dados.Contains(codigo))
        {
            return DerivacoesDaOferta.RecusaDeConfiguracao();
        }

        if (!codigos.Add(codigo))
        {
            return new DomainError(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                "Há dado do candidato com mais de uma configuração de derivação neste processo.");
        }

        return null;
    }

    internal static IReadOnlyList<FieldError> ColisoesDasDerivacoes(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<ConfiguracaoDerivacaoDado> derivacoes, Func<int, string>? caminho = null) =>
        ConferirColisoesDasDerivacoes(derivacoes, caminho ?? CaminhoNoDocumento,
            CodigosDaColeta(configuracao.Coleta.Campos, configuracao.Coleta.GruposColetados));

    private static IEnumerable<string> CodigosDaColeta(IEnumerable<DadoColetado> dados, IEnumerable<GrupoColetado> grupos) =>
        dados.Select(static dado => dado.DadoCodigo)
            .Concat(grupos.SelectMany(static grupo => grupo.Subitens.Select(static campo => campo.DadoCodigo).Append(grupo.Codigo)));

    /// <summary>Confere se os códigos dos cálculos já são usados na coleta.</summary>
    private static IReadOnlyList<FieldError> ConferirColisoesDasDerivacoes(
        IReadOnlyList<ConfiguracaoDerivacaoDado> derivacoes, Func<int, string> caminho, IEnumerable<string> codigosDaColeta)
    {
        ArgumentNullException.ThrowIfNull(derivacoes);
        ArgumentNullException.ThrowIfNull(codigosDaColeta);
        HashSet<string> codigos = new(codigosDaColeta, StringComparer.Ordinal);
        return [.. derivacoes.Select((derivacao, posicao) => (derivacao, posicao))
            .Where(item => codigos.Contains(item.derivacao.CodigoDado))
            .Select(item => new FieldError(caminho(item.posicao),
                new DomainError(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                    MensagemDeColisao)))];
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
        IReadOnlyList<FieldError> colisoes = ColisoesDaColetaEditada(configuracao, dadosColetados, grupos);
        if (colisoes.Count > 0) return Result.ValidationFailure(colisoes);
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

    private static IReadOnlyList<FieldError> ColisoesDaColetaEditada(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos) =>
        ConferirColisoesDasDerivacoes(configuracao.Coleta.RegrasDerivacao, posicao =>
            dados.Any(dado => dado.DadoCodigo == configuracao.Coleta.RegrasDerivacao[posicao].CodigoDado) ? "itens" : "grupos",
            CodigosDaColeta(dados, grupos));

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
