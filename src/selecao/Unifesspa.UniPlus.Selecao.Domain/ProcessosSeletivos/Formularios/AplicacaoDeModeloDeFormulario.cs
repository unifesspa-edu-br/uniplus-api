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
        ConferenciaDaCopia conferencia = ConferirProposta(configuracao, copia, existente,
            ColetaEnviada.DosAceitos(copia.Conteudo.Itens, copia.Conteudo.Grupos, PosicoesEnviadas.Nenhuma), new HashSet<string>(), [.. copia.Conteudo.Paginas]);
        List<FieldError> erros = [.. conferencia.Erros, .. conferencia.Citacoes];
        if (erros.Count > 0) return Result<PlanoDaCopiaDoModelo>.ValidationFailure(erros);
        VincularAoFormulario(copia, existente);
        return Result<PlanoDaCopiaDoModelo>.Success(new PlanoDaCopiaDoModelo(copia, conferencia.Novo, existente, conferencia.Mudanca));
    }

    internal static ConferenciaDaCopia ConferirProposta(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia,
        FormularioProcesso existente, ColetaEnviada enviada, IReadOnlySet<string> dadosRecusados, IReadOnlyList<PaginaDoFormulario?> paginas)
    {
        // Sem todas as páginas, as regras do conjunto não podem ser concluídas.
        Result<FormularioProcesso>? criado = paginas.Any(static p => p is null) ? null : FormularioProcesso.Criar(existente.Declarado,
            configuracao.CronogramaLido(), copia.Conteudo.Titulo, [.. copia.Conteudo.Paginas.Select(static p => p.ComOrdem(p.Ordem))], copia.Origem);
        FormularioProcesso novo = criado is { IsSuccess: true } ? criado.Value! : FormularioProcesso.Proposto(existente.Declarado, copia.Conteudo.Paginas);
        novo.DeclararConsequenciaDaFaltaDeEnvio(existente.ConsequenciaDaFaltaDeEnvio);
        novo.DeclararPrazoDeEnvio(existente.PrazoDeEnvio);
        ConferenciaDaCopia conferencia = Conferir(configuracao, copia, novo, existente, enviada, dadosRecusados);
        IReadOnlyList<FieldError> forma = criado is null ? FormaParcial(configuracao, existente, copia, paginas) : criado.Errors;
        return conferencia with { Erros = [.. forma, .. conferencia.Erros] };
    }

    private static IReadOnlyList<FieldError> FormaParcial(ConfiguracaoDeclarada configuracao, FormularioProcesso existente,
        CopiaDeModeloDeFormulario copia, IReadOnlyList<PaginaDoFormulario?> paginas) =>
        [.. FormaDoCabecalho.ValidarTitulo(copia.Conteudo.Titulo),
            .. RegrasDosFormularios.RecusasDaEstruturaDasPaginas(configuracao, existente.Declarado.FaseId, existente.Declarado.Obrigatorio, paginas)];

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
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso novo, FormularioProcesso existente, ColetaEnviada enviada, IReadOnlyList<FieldError> ordem)
    {
        List<FieldError> erros = [.. FormaDoItem.ValidarQuantidade(CitacoesDosFormularios.QuantidadeNoTeto(copia.Conteudo.Itens.Count, copia.Conteudo.Grupos))];
        erros.AddRange(EstruturaFormulario.ValidarItens(novo.Estrutura, enviada.Posicoes.PaginasNaoMontadas, enviada.ParaEstrutura(), secaoObrigatoria: false));
        erros.AddRange(ItensDeOutrosFormularios(configuracao, existente, enviada));

        erros.AddRange(CodigosDeOutrosFormularios(configuracao, copia, existente, enviada));
        erros.AddRange(copia.DerivacoesNovas
            .Where(static c => CalculadosPelaOfertaDeVagas.Dados.Contains(c.CodigoDado))
            .Select(static c => new FieldError("derivacoes", DerivacoesDaOferta.RecusaDeConfiguracao())));

        erros.AddRange(ordem);
        erros.AddRange(DerivacoesRepetidas(configuracao, copia));
        erros.AddRange(RegrasDosFormularios.UnicidadeDosTermos(copia.Conteudo.Termos.Select(static t => t.Declarado)));
        return erros;
    }

    // O formulário da inscrição traz para si o item que um formulário fora da inscrição coletava, e a citação desse
    // formulário continua válida. O item que outro formulário da inscrição coleta não se traz: o formulário anterior
    // ficaria sem o dado que coleta, e a cópia deve preservar a coleta dos outros formulários da inscrição.
    private static IEnumerable<FieldError> ItensDeOutrosFormularios(
        ConfiguracaoDeclarada configuracao, FormularioProcesso existente, ColetaEnviada enviada)
    {
        bool destinoDaInscricao = configuracao.EhDaInscricao(existente.Declarado);
        IReadOnlySet<Guid> daInscricao = configuracao.IdsDaInscricao();
        IEnumerable<DadoColetado> outros = configuracao.Coleta.Itens.Where(f => f.FormularioId != existente.Id
            && (!destinoDaInscricao || (f.FormularioId is { } dono && daInscricao.Contains(dono))));
        return enviada.Itens.SelectMany((item, i) => outros.Where(f => f.DadoCodigo == item.DadoCodigo)
            .Select(f => new FieldError($"itens[{i}].dadoCodigo", new DomainError(DadoColetadoErrorCodes.DadoDuplicado,
                $"O dado '{f.DadoCodigo}' já é coletado pelo formulário de {configuracao.Coleta.CodigoDoDono(f)}."), Origem: f.DadoCodigo)));
    }

    private static IEnumerable<FieldError> DerivacoesRepetidas(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia)
    {
        HashSet<string> derivados = new(configuracao.Coleta.RegrasDerivacao.Select(static c => c.CodigoDado), StringComparer.Ordinal);
        return copia.DerivacoesNovas.Where(c => !derivados.Add(c.CodigoDado))
            .Select(static c => new FieldError("derivacoes", new DomainError(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                $"O dado '{c.CodigoDado}' tem mais de uma configuração de derivação neste processo."), Origem: c.CodigoDado));
    }

    // A cópia substitui os grupos do próprio formulário; os dos outros continuam, e nem item, nem grupo,
    // nem campo de grupo, nem derivação da cópia repete o código de um deles ou de um campo deles. O
    // grupo e o campo de grupo da cópia também não repetem dado de outro formulário: diferente do item,
    // não são trazidos de outro formulário.
    private static IEnumerable<FieldError> CodigosDeOutrosFormularios(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso existente, ColetaEnviada enviada)
    {
        HashSet<string> dosGruposDeOutros = new(
            configuracao.Coleta.GruposColetados.Where(g => g.FormularioId != existente.Id).SelectMany(static g => g.Subitens.Select(static s => s.DadoCodigo).Append(g.Codigo)),
            StringComparer.Ordinal);
        foreach ((ItemEnviado item, int indice) in enviada.Itens.Select((item, indice) => (item, indice)))
            if (dosGruposDeOutros.Contains(item.DadoCodigo))
                yield return new FieldError($"itens[{indice}].dadoCodigo", UnicidadeEntreFormularios.CodigoDeOutroFormulario(item.DadoCodigo), Origem: item.DadoCodigo);
        foreach (ConfiguracaoDerivacaoDado derivacao in copia.DerivacoesNovas.Where(d => dosGruposDeOutros.Contains(d.CodigoDado)))
            yield return new FieldError("derivacoes", UnicidadeEntreFormularios.CodigoDeOutroFormulario(derivacao.CodigoDado), Origem: derivacao.CodigoDado);
        foreach (FieldError recusa in CodigosDosGrupos(configuracao, existente, enviada, dosGruposDeOutros))
            yield return recusa;
    }

    private static IEnumerable<FieldError> CodigosDosGrupos(
        ConfiguracaoDeclarada configuracao, FormularioProcesso existente, ColetaEnviada enviada, HashSet<string> dosGruposDeOutros)
    {
        HashSet<string> deOutros = new(dosGruposDeOutros.Concat(configuracao.Coleta.Itens
            .Where(f => f.FormularioId != existente.Id).Select(static f => f.DadoCodigo)), StringComparer.Ordinal);
        foreach ((GrupoEnviado grupo, int i) in enviada.Grupos.Select((grupo, i) => (grupo, i)))
        {
            if (deOutros.Contains(grupo.Codigo))
                yield return new FieldError($"grupos[{i}].codigo", UnicidadeEntreFormularios.CodigoDeOutroFormulario(grupo.Codigo), Origem: grupo.Codigo);
            foreach ((ItemEnviado campo, int k) in grupo.Campos.Select((campo, k) => (campo, k)))
                if (deOutros.Contains(campo.DadoCodigo))
                    yield return new FieldError($"grupos[{i}].subitens[{k}].dadoCodigo", UnicidadeEntreFormularios.CodigoDeOutroFormulario(campo.DadoCodigo), Origem: campo.DadoCodigo);
        }
    }

    internal static ConferenciaDaCopia Conferir(
        ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso novo, FormularioProcesso existente, ColetaEnviada enviada, IReadOnlySet<string> dadosRecusados)
    {
        IReadOnlyList<FieldError> codigos = RegrasDaColeta.RecusasDosCodigosEnviados(configuracao, existente, enviada, copia.CatalogoDosDados);
        IReadOnlyList<FieldError> ordem = RegrasDaColeta.RecusasDaOrdem(configuracao, existente, enviada.ItensComOrdemLida(), enviada.GruposComOrdemLida(), copia.CatalogoDosDados);
        HashSet<string> daCopia = CodigosDosItensDaCopia(copia);
        List<FieldError> erros = ErrosDaCopia(configuracao, copia, novo, existente, enviada, ordem);
        erros.AddRange(codigos);
        MudancaDaConfiguracao mudanca = MudancaDaCopia(configuracao, copia, existente, daCopia);
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DaAplicacaoDeModelo(existente, novo, PosicoesEnviadas.Nenhuma) with { DadosNaoJulgados = dadosRecusados };
        return new(erros, ConferenciaDaMudancaDosFormularios.Conferir(configuracao, mudanca, copia.CatalogoDosDados, gravacao), mudanca, novo);
    }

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

internal sealed record ConferenciaDaCopia(IReadOnlyList<FieldError> Erros, IReadOnlyList<FieldError> Citacoes, MudancaDaConfiguracao Mudanca, FormularioProcesso Novo);
