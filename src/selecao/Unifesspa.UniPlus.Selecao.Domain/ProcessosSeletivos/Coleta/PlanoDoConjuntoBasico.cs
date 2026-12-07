namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PlanoDoConjuntoBasico(
    FormularioProcesso Formulario,
    ConjuntoBasicoRecopiado Conjunto,
    IReadOnlyList<(DadoColetado Existente, DadoColetado Novo)> Atualizacoes,
    IReadOnlyList<DadoColetado> ItensDoAutor,
    IReadOnlyList<GrupoColetado> GruposDoAutor,
    MudancaDaConfiguracao Mudanca,
    IReadOnlySet<DadoColetado> ItensSubstituidos)
{
    internal static PlanoDoConjuntoBasico? Planejar(ConfiguracaoDeclarada configuracao, ConjuntoBasicoRecopiado? conjunto)
    {
        if (conjunto is null || configuracao.Coleta.FormularioDe(conjunto.Formulario) is not { } formulario) return null;
        List<DadoColetado> existentes = [.. configuracao.Coleta.Itens.Where(i => i.FormularioId == formulario.Id)];
        List<GrupoColetado> grupos = [.. configuracao.Coleta.GruposDo(formulario)];
        return Montar(formulario, conjunto, existentes, grupos);
    }

    private static PlanoDoConjuntoBasico Montar(FormularioProcesso formulario, ConjuntoBasicoRecopiado conjunto,
        List<DadoColetado> existentes, List<GrupoColetado> grupos)
    {
        Dictionary<string, DadoColetado> novos = conjunto.Itens.ToDictionary(i => i.DadoCodigo, StringComparer.Ordinal);
        List<DadoColetado> basicos = [.. existentes.Where(i => novos.ContainsKey(i.DadoCodigo))];
        List<DadoColetado> saem = [.. existentes.Where(i => DaSecao(i.PaginaCodigo) && !novos.ContainsKey(i.DadoCodigo))];
        List<GrupoColetado> gruposSaem = [.. grupos.Where(g => DaSecao(g.PaginaCodigo))];
        List<DadoColetado> entram = [.. conjunto.Itens.Where(i => !basicos.Any(e => e.DadoCodigo == i.DadoCodigo))];
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo(saem.Concat(gruposSaem.SelectMany(g => g.Subitens)), entram), GruposColetados = Troca.Retirando(gruposSaem) };
        return new(formulario, conjunto, [.. basicos.Select(i => (i, novos[i.DadoCodigo]))],
            [.. existentes.Except(saem).Except(basicos)], [.. grupos.Except(gruposSaem)], mudanca, Substituidos(existentes, grupos));
    }

    /// <summary>Os itens do formulário que o conjunto do código troca ou retira: os dos dados do conjunto, os da seção reservada e os campos dos grupos dela.</summary>
    internal static IReadOnlySet<DadoColetado> Substituidos(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario) =>
        Substituidos([.. configuracao.Coleta.Itens.Where(i => i.FormularioId == formulario.Id)], [.. configuracao.Coleta.GruposDo(formulario)]);

    private static HashSet<DadoColetado> Substituidos(IEnumerable<DadoColetado> existentes, IEnumerable<GrupoColetado> grupos) =>
        new HashSet<DadoColetado>(
            [.. existentes.Where(i => ConjuntoBasicoDaInscricao.Dados.Contains(i.DadoCodigo) || DaSecao(i.PaginaCodigo)),
                .. grupos.Where(g => DaSecao(g.PaginaCodigo)).SelectMany(static g => g.Subitens)],
            ReferenceEqualityComparer.Instance);

    /// <summary>O formulário já tem o conteúdo do código: nada seria trocado, retirado, acrescentado nem reordenado.</summary>
    internal bool SemMudanca =>
        Mudanca.Campos.Saem.Count == 0 && Mudanca.Campos.Entram.Count == 0 && Mudanca.GruposColetados.Saem.Count == 0
        && Atualizacoes.All(static a => a.Existente.TemOConteudoDoConjunto(a.Novo))
        && ItensDoAutor.All(i => i.Ordem == Conjunto.OrdensDosItens.GetValueOrDefault(i.DadoCodigo, i.Ordem))
        && GruposDoAutor.All(g => g.Ordem == Conjunto.OrdensDosGrupos.GetValueOrDefault(g.Codigo, g.Ordem))
        && Formulario.TemASecaoAjustada(Conjunto.Secao, Conjunto.OrdensDasPaginas);

    /// <summary>As recusas das páginas do formulário como ficariam depois do ajuste, pela mesma regra da gravação.</summary>
    internal IReadOnlyList<FieldError> RecusasDasPaginas(ConfiguracaoDeclarada configuracao) =>
        EstruturaFormulario.ValidarPaginas(configuracao.Estrutura(Formulario.Declarado), FormularioFinal.Estrutura);

    /// <summary>As recusas da estrutura e dos códigos da coleta depois do ajuste.</summary>
    internal Result RecusasDaEstruturaFinal(ConfiguracaoDeclarada configuracao) =>
        RegrasDaColeta.ConferirDadosColetados(configuracao, FormularioFinal, ColetaEnviada.DosAceitos(ItensFinais, GruposFinais, PosicoesEnviadas.Nenhuma), Conjunto.Catalogo,
            RegrasDaColeta.RecusasDosCodigosDaColeta(configuracao, FormularioFinal, ItensFinais, GruposFinais, Conjunto.Catalogo));

    private FormularioProcesso FormularioFinal => Formulario.ComASecaoAjustada(Conjunto.Secao, Conjunto.OrdensDasPaginas);

    private IReadOnlyList<DadoColetado> ItensFinais =>
        [.. Conjunto.Itens, .. ItensDoAutor.Select(i => i.ComOrdem(Conjunto.OrdensDosItens.GetValueOrDefault(i.DadoCodigo, i.Ordem)))];

    private IReadOnlyList<GrupoColetado> GruposFinais =>
        [.. GruposDoAutor.Select(g => g.ComOrdem(Conjunto.OrdensDosGrupos.GetValueOrDefault(g.Codigo, g.Ordem)))];

    internal IReadOnlyList<FieldError> ConferirRemocoes(IReadOnlySet<string> dadosJaColetados) =>
        [.. Mudanca.Campos.Saem.Where(i => dadosJaColetados.Contains(i.DadoCodigo))
            .Select(i => new FieldError(null, PendenciasDosFormularios.DadoJaColetadoRemovido(i.DadoCodigo)))];

    internal void Aplicar()
    {
        foreach ((DadoColetado existente, DadoColetado novo) in Atualizacoes) existente.AdotarDoConjuntoBasico(novo);
        foreach (DadoColetado item in ItensDoAutor.Where(i => Conjunto.OrdensDosItens.ContainsKey(i.DadoCodigo)))
            item.DeslocarOrdem(Conjunto.OrdensDosItens[item.DadoCodigo]);
        foreach (GrupoColetado grupo in GruposDoAutor.Where(g => Conjunto.OrdensDosGrupos.ContainsKey(g.Codigo)))
            grupo.DeslocarOrdem(Conjunto.OrdensDosGrupos[grupo.Codigo]);
        Formulario.AjustarSecaoDosDadosBasicos(Conjunto.Secao, Conjunto.OrdensDasPaginas);
        foreach (DadoColetado item in Mudanca.Campos.Entram) item.VincularFormulario(Formulario);
    }

    private static bool DaSecao(string? pagina) => string.Equals(pagina, ConjuntoBasicoDaInscricao.CodigoDaSecao, StringComparison.Ordinal);
}
