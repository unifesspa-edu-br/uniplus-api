namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As recusas de aplicar um modelo de formulário, que substitui o conteúdo do formulário do código, que o processo já
/// precisa ter: ele mantém a identidade, a fase, a obrigatoriedade e a consequência da falta de envio. Todas rodam antes
/// de qualquer mutação, e o formulário novo é conferido por inteiro; nos outros formulários só a citação que a cópia
/// invalida é recusada.
/// </summary>
internal static class AplicacaoDeModeloDeFormulario
{
    internal static Result<PlanoDaCopiaDoModelo> Planejar(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(copia);

        return configuracao.Coleta.FormularioDe(copia.Formulario) is { } existente
            ? PlanejarSobre(configuracao, copia, existente)
            : Result<PlanoDaCopiaDoModelo>.ValidationFailure([new FieldError("formularioCodigo", RegrasDosFormularios.FormularioInexistente())]);
    }

    private static Result<PlanoDaCopiaDoModelo> PlanejarSobre(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso existente)
    {
        Result<FormularioProcesso> formulario = FormularioProcesso.Criar(
            existente.Declarado, configuracao.CronogramaLido(), copia.Conteudo.Titulo, copia.Conteudo.Paginas, copia.Origem);
        if (formulario.IsFailure)
        {
            return Result<PlanoDaCopiaDoModelo>.ValidationFailure(formulario.Errors);
        }

        // O modelo não traz a consequência da falta de envio: a declaração que o processo já tem se mantém.
        formulario.Value!.DeclararConsequenciaDaFaltaDeEnvio(existente.ConsequenciaDaFaltaDeEnvio);
        formulario.Value.DeclararPrazoDeEnvio(existente.PrazoDeEnvio);
        return ConferirCopia(configuracao, copia, formulario.Value!, existente);
    }

    private static Result<PlanoDaCopiaDoModelo> ConferirCopia(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso novo, FormularioProcesso existente)
    {
        HashSet<string> daCopia = CodigosDosItensDaCopia(copia);
        List<FieldError> erros = [.. ErrosDaCopia(configuracao, copia, novo, existente, daCopia)];
        (IReadOnlyList<FieldError> citacoes, IReadOnlyList<FieldError> codigos, MudancaDaConfiguracao mudanca) = ConferirCitacoesDaCopia(configuracao, copia, novo, existente, erros);
        if (!RegrasDosFormularios.CodigosImpedemConferencia(erros)) erros.AddRange(codigos);
        erros.AddRange(citacoes);
        if (erros.Count > 0) return Result<PlanoDaCopiaDoModelo>.ValidationFailure(erros);
        VincularAoFormulario(copia, existente);
        return Result<PlanoDaCopiaDoModelo>.Success(new PlanoDaCopiaDoModelo(copia, novo, existente, mudanca));
    }

    private static void VincularAoFormulario(CopiaDeModeloDeFormulario copia, FormularioProcesso formulario)
    {
        VincularItensEGrupos(copia, formulario);
        foreach (TermoExigidoFormulario termo in copia.Conteudo.Termos)
            termo.VincularFormulario(formulario);
    }

    private static void VincularItensEGrupos(CopiaDeModeloDeFormulario copia, FormularioProcesso formulario)
    {
        foreach (DadoColetado item in copia.Conteudo.Itens)
            item.VincularFormulario(formulario);
        foreach (GrupoColetado grupo in copia.Conteudo.Grupos)
            grupo.VincularFormulario(formulario);
    }

    private static List<FieldError> ErrosDaCopia(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso novo, FormularioProcesso existente, HashSet<string> daCopia)
    {
        List<FieldError> erros = [.. FormaDoItem.ValidarQuantidade(CitacoesDosFormularios.QuantidadeNoTeto(copia.Conteudo.Itens.Count, copia.Conteudo.Grupos))];
        erros.AddRange(EstruturaFormulario.ValidarItens(novo.Estrutura, CitacoesDosFormularios.ParaEstrutura(copia.Conteudo.Itens, copia.Conteudo.Grupos), secaoObrigatoria: false));
        erros.AddRange(ItensDeOutrosFormularios(configuracao, existente, daCopia));

        erros.AddRange(CodigosDeOutrosFormularios(configuracao, copia, existente));
        erros.AddRange(copia.DerivacoesNovas
            .Where(static c => CalculadosPelaOfertaDeVagas.Dados.Contains(c.CodigoDado))
            .Select(static c => new FieldError("derivacoes", DerivacoesDaOferta.RecusaDeConfiguracao())));

        erros.AddRange(DerivacoesRepetidas(configuracao, copia));
        erros.AddRange(UnicidadeDosTermosDaCopia(copia));
        return erros;
    }

    // O formulário da inscrição traz para si o item que um formulário fora da inscrição coletava, e a citação desse
    // formulário continua válida. O item que outro formulário da inscrição coleta não se traz: o formulário anterior
    // ficaria sem o dado que coleta, e a cópia deve preservar a coleta dos outros formulários da inscrição.
    private static IEnumerable<FieldError> ItensDeOutrosFormularios(
        ConfiguracaoDeclarada configuracao, FormularioProcesso existente, HashSet<string> daCopia)
    {
        bool destinoDaInscricao = configuracao.EhDaInscricao(existente.Declarado);
        IReadOnlySet<Guid> daInscricao = configuracao.IdsDaInscricao();
        return configuracao.Coleta.Itens
            .Where(f => f.FormularioId != existente.Id && daCopia.Contains(f.DadoCodigo)
                && (!destinoDaInscricao || (f.FormularioId is { } dono && daInscricao.Contains(dono))))
            .OrderBy(static f => f.DadoCodigo, StringComparer.Ordinal)
            .Select(f => new FieldError("itens", new DomainError(DadoColetadoErrorCodes.DadoDuplicado,
                $"O dado '{f.DadoCodigo}' já é coletado pelo formulário de {configuracao.Coleta.CodigoDoDono(f)}.")));
    }

    private static IEnumerable<FieldError> DerivacoesRepetidas(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia)
    {
        HashSet<string> derivados = new(configuracao.Coleta.RegrasDerivacao.Select(static c => c.CodigoDado), StringComparer.Ordinal);
        return copia.DerivacoesNovas.Where(c => !derivados.Add(c.CodigoDado))
            .Select(static c => new FieldError("derivacoes", new DomainError(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                $"O dado '{c.CodigoDado}' tem mais de uma configuração de derivação neste processo.")));
    }

    // A cópia substitui os grupos do próprio formulário; os dos outros continuam, e nem item, nem grupo,
    // nem campo de grupo, nem derivação da cópia repete o código de um deles ou de um campo deles. O
    // grupo e o campo de grupo da cópia também não repetem dado de outro formulário: diferente do item,
    // não são trazidos de outro formulário.
    private static IEnumerable<FieldError> CodigosDeOutrosFormularios(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso existente)
    {
        HashSet<string> dosGruposDeOutros = new(
            configuracao.Coleta.GruposColetados.Where(g => g.FormularioId != existente.Id).SelectMany(static g => g.Subitens.Select(static s => s.DadoCodigo).Append(g.Codigo)),
            StringComparer.Ordinal);
        foreach (string codigo in CodigosJaUsadosPorGrupos(copia, dosGruposDeOutros))
        {
            yield return new FieldError("itens", UnicidadeEntreFormularios.CodigoDeOutroFormulario(codigo));
        }

        foreach (FieldError recusa in CodigosDosGrupos(configuracao, copia, existente, dosGruposDeOutros))
            yield return recusa;
    }

    private static IEnumerable<string> CodigosJaUsadosPorGrupos(CopiaDeModeloDeFormulario copia, HashSet<string> dosGruposDeOutros) =>
        copia.Conteudo.Itens.Select(static i => i.DadoCodigo).Concat(copia.DerivacoesNovas.Select(static c => c.CodigoDado))
            .Where(dosGruposDeOutros.Contains).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);

    private static IEnumerable<FieldError> CodigosDosGrupos(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso existente, HashSet<string> dosGruposDeOutros)
    {
        HashSet<string> deOutros = new(dosGruposDeOutros.Concat(configuracao.Coleta.Itens
            .Where(f => f.FormularioId != existente.Id).Select(static f => f.DadoCodigo)), StringComparer.Ordinal);
        for (int indice = 0; indice < copia.Conteudo.Grupos.Count; indice++)
        {
            GrupoColetado grupo = copia.Conteudo.Grupos[indice];
            if (grupo.Subitens.Select(static s => s.DadoCodigo).Prepend(grupo.Codigo).FirstOrDefault(deOutros.Contains) is { } repetido)
                yield return new FieldError($"grupos[{indice}]", UnicidadeEntreFormularios.CodigoDeOutroFormulario(repetido));
        }
    }

    internal static (IReadOnlyList<FieldError> Citacoes, IReadOnlyList<FieldError> Codigos, MudancaDaConfiguracao Mudanca) ConferirCitacoesDaCopia(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso novo,
        FormularioProcesso existente, IReadOnlyList<FieldError> erros)
    {
        IReadOnlyList<FieldError> codigos = RegrasDaColeta.RecusasDosCodigosDaColeta(
            configuracao, existente, copia.Conteudo.Itens, copia.Conteudo.Grupos, copia.CatalogoDosDados);
        HashSet<string> daCopia = CodigosDosItensDaCopia(copia);
        MudancaDaConfiguracao mudanca = MudancaDaCopia(configuracao, copia, existente, daCopia);
        if (RegrasDosFormularios.CodigosImpedemConferencia(erros) || codigos.Count > 0) return ([], codigos, mudanca);
        PosicoesEnviadas posicoes = PosicoesEnviadas.Nenhuma;
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DaAplicacaoDeModelo(existente, novo, posicoes);
        return (ConferenciaDaMudancaDosFormularios.Conferir(configuracao, mudanca, copia.CatalogoDosDados, gravacao), codigos, mudanca);
    }

    internal static List<FieldError> UnicidadeDosTermosDaCopia(CopiaDeModeloDeFormulario copia) =>
        FormaDoTermo.ConferirUnicidade([.. copia.Conteudo.Termos.Select(static t => ((string?, int)?)(t.Codigo, t.Ordem))]);

    internal static HashSet<string> CodigosDosItensDaCopia(CopiaDeModeloDeFormulario copia) =>
        new(copia.Conteudo.Itens.Select(static item => item.DadoCodigo), StringComparer.Ordinal);

    internal static MudancaDaConfiguracao MudancaDaCopia(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso existente, HashSet<string> daCopia) => new()
        {
            Campos = Troca.Substituindo(
                configuracao.Coleta.Campos.Where(f => f.FormularioId == existente.Id || (f.GrupoColetadoId is null && daCopia.Contains(f.DadoCodigo))),
                [.. copia.Conteudo.Itens, .. copia.Conteudo.Grupos.SelectMany(static g => g.Subitens)]),
            GruposColetados = Troca.Substituindo(configuracao.Coleta.GruposDo(existente), copia.Conteudo.Grupos),
            TermosExigidos = Troca.Substituindo(configuracao.Coleta.TermosDo(existente), copia.Conteudo.Termos),
            RegrasDerivacao = Troca.Acrescentando(copia.DerivacoesNovas),
        };
}
