namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;
using Domain.ProcessosSeletivos.Coleta;
using Domain.ProcessosSeletivos.Edicao;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ProcessosSeletivos.Referencias;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Calcula a cópia do modelo para o processo sem mudá-lo: as páginas, os itens e os termos passam pelos
/// resolvedores da escrita do formulário (ADR-0125), e o estado final é conferido contra o catálogo antes
/// de o agregado receber a cópia. Antes, o modelo precisa estar ativo, servir ao tipo do processo e ter os
/// pressupostos coletados pela inscrição.
/// </summary>
internal sealed class PlanejamentoDaAplicacaoDoModelo(
    ProcessoSeletivo processo,
    FormularioProcesso formularioDoProcesso,
    ModeloFormularioView modelo,
    CadastrosDaAplicacaoDoModelo cadastros)
{
    private readonly RelatorioDaAplicacaoDoModelo _relatorio = new();

    public async Task<Result<PlanoDaAplicacaoDoModelo>> PlanejarAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await cadastros.Dados.ListarAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<string, string> descricoes = await DescricoesDasModalidades.LerAsync(cadastros.Modalidades, cancellationToken).ConfigureAwait(false);
        ContextoDoCatalogo contexto = PrepararCatalogoParaAplicacao(catalogo, descricoes);
        ConteudoDoModeloInput conteudo = modelo.Conteudo;
        FormularioSelecionado formulario = new SelecaoDoFormularioDoModelo(processo, formularioDoProcesso, contexto, _relatorio).Copiar(conteudo);
        TermosSelecionados termos = await new SelecaoDosTermosDoModelo(cadastros.Termos, _relatorio)
            .SelecionarAsync(conteudo.Termos ?? [], cancellationToken).ConfigureAwait(false);

        PartesResolvidas copia = await ResolverAsync(contexto, conteudo, formulario, termos, cancellationToken).ConfigureAwait(false);
        return Concluir(contexto, conteudo, formulario, termos, copia);
    }

    private ContextoDoCatalogo PrepararCatalogoParaAplicacao(IReadOnlyList<DadoCandidatoView> catalogo, IReadOnlyDictionary<string, string> descricoes)
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(processo, catalogo, descricoes);
        return processo.DistribuicaoVagas.Count == 0 ? contexto.ComModalidadesSemConferenciaDeValor() : contexto;
    }

    private Result<PlanoDaAplicacaoDoModelo> Concluir(ContextoDoCatalogo contexto, ConteudoDoModeloInput conteudo,
        FormularioSelecionado formulario, TermosSelecionados termos, PartesResolvidas copia)
    {
        PlanoDaAplicacaoDoModelo plano = NovoPlano(conteudo, formulario, termos, copia, contexto);
        List<FieldError> aplicacao = [.. formulario.Recusas, .. copia.Recusas];
        HashSet<string> recusados = new(ResolucaoDosItensNoCatalogo.DadosRecusados(
            formulario.Itens.Entradas, formulario.Itens.Itens, formulario.Grupos.Entradas, formulario.Grupos.Grupos, aplicacao), StringComparer.Ordinal);
        recusados.UnionWith(copia.DadosRecusados);
        ColetaEnviada enviada = new([.. formulario.Itens.Entradas.Select(i => ConversorDaColetaEnviada.ParaEnviado(i, null))],
            [.. formulario.Grupos.Entradas.Select(ConversorDaColetaEnviada.ParaEnviado)],
            EscritaDasPaginasDoFormulario.Posicoes(formulario.EntradasDasPaginas, formulario.Paginas.PorPosicao));
        RecusasDaCopiaDoModelo conferencia = ConferenciaDasCitacoesDaCopiaDoModelo.Conferir(processo.Declaracao(), plano.Copia, enviada, recusados, formulario.Paginas.PorPosicao);
        Result vinculo = ConferirVinculoNovo(contexto, formulario, copia);
        FieldError[] recusas = [.. RecusasDaCopia(plano, formulario, termos, aplicacao, conferencia), .. vinculo.Errors.Select(static e => PosicaoNoModelo.NoModelo(e))];
        return recusas.Length == 0 ? Result<PlanoDaAplicacaoDoModelo>.Success(plano) : Recusar(recusas);
    }

    private static IReadOnlyList<FieldError> RecusasDaCopia(PlanoDaAplicacaoDoModelo plano, FormularioSelecionado formulario,
        TermosSelecionados termos, IReadOnlyList<FieldError> aplicacao, RecusasDaCopiaDoModelo conferencia)
    {
        IndicesNoModelo entradas = new(formulario.Itens.IndicesNoModelo, formulario.Grupos.IndicesNoModelo, termos.IndicesNoModelo);
        return [.. aplicacao, .. conferencia.Erros.Select(entradas.RecusaDoAgregado),
            .. conferencia.Citacoes.Select(plano.Indices.RecusaDoAgregado)];
    }

    private static Result<PlanoDaAplicacaoDoModelo> Recusar(IReadOnlyList<FieldError> recusas) =>
        Result<PlanoDaAplicacaoDoModelo>.ValidationFailure([.. recusas.OrderBy(OrdemDaRecusa)]);

    private static int OrdemDaRecusa(FieldError recusa) => recusa.Error.Code switch
    {
        PredicadoDnfErrorCodes.DadoDesconhecido => 0,
        PredicadoDnfErrorCodes.ValorForaDoDominio => 1,
        _ => 2,
    };

    // Os derivados citados vêm das partes que entram na cópia e das regras padrão do catálogo, e o universo
    // da configuração final é o que o processo coleta e deriva depois dela. O termo cita também o derivado do
    // sistema cujas dependências o processo coleta depois da cópia e o que a classificação produz; a regra de derivação, não.
    private async Task<PartesResolvidas> ResolverAsync(
        ContextoDoCatalogo contexto,
        ConteudoDoModeloInput conteudo,
        FormularioSelecionado formulario,
        TermosSelecionados termos,
        CancellationToken cancellationToken)
    {
        SelecaoDasDerivacoesDoModelo derivacoes = new(processo, contexto, cadastros.Dados, _relatorio);
        string[] citados = DadosCitadosPeloModelo.Todos(conteudo, formulario, termos);
        DerivacoesEscolhidas escolhidas = await derivacoes.EscolherAsync(citados, cancellationToken).ConfigureAwait(false);
        FieldError? semDistribuicaoDeVagas = derivacoes.ConferirModalidade(citados, escolhidas.ACopiar);

        return ResolverPartes(contexto, formulario, termos, derivacoes, escolhidas, semDistribuicaoDeVagas);
    }

    private PartesResolvidas ResolverPartes(ContextoDoCatalogo contexto, FormularioSelecionado formulario, TermosSelecionados termos,
        SelecaoDasDerivacoesDoModelo derivacoes, DerivacoesEscolhidas escolhidas, FieldError? semDistribuicaoDeVagas)
    {
        HashSet<string> coletados = new(processo.DadosColetados.Select(static f => f.DadoCodigo)
            .Concat(formulario.Itens.Itens.Select(static i => i.DadoCodigo)), StringComparer.Ordinal);
        HashSet<string> universo = DadosDisponiveisNaAplicacao(contexto, coletados, escolhidas);
        DerivacoesResolvidas resolvidas = derivacoes.Resolver(escolhidas.ACopiar, universo);
        TermosResolvidos termosResolvidos = SelecaoDosTermosDoModelo.Resolver(termos, contexto);
        List<FieldError> recusas = [.. escolhidas.Recusas];
        if (semDistribuicaoDeVagas is not null) recusas.Add(semDistribuicaoDeVagas);
        recusas.AddRange(resolvidas.Recusas);
        recusas.AddRange(termosResolvidos.Recusas);
        HashSet<string> dadosRecusados = new(escolhidas.CodigosRecusados.Concat(resolvidas.CodigosRecusados), StringComparer.Ordinal);
        if (semDistribuicaoDeVagas is not null) dadosRecusados.UnionWith(contexto.DadosDeModalidadeSemConferenciaDeValor);
        return new PartesResolvidas(resolvidas.Derivacoes, termosResolvidos.Termos, recusas, dadosRecusados);
    }

    private HashSet<string> DadosDisponiveisNaAplicacao(ContextoDoCatalogo contexto, HashSet<string> coletados, DerivacoesEscolhidas escolhidas) =>
        new(coletados.Concat(processo.DerivacoesEfetivas().Select(static r => r.CodigoDado))
            .Concat(escolhidas.ACopiar.Select(static d => d.CodigoDado).OfType<string>())
            .Concat(contexto.DadosDeModalidadeSemConferenciaDeValor), StringComparer.Ordinal);

    // O valor desativado no catálogo é recusado como vínculo novo; o que o processo já citava continua.
    private Result ConferirVinculoNovo(ContextoDoCatalogo contexto, FormularioSelecionado formulario, PartesResolvidas copia) =>
        ConferenciaDeVinculoNovo.Conferir(
            contexto.Dados,
            ReferenciasVivas.Vinculos(processo.Declaracao()),
            VinculosDeDados.De(
                formulario.Itens.Itens.Concat(formulario.Grupos.Grupos.SelectMany(static g => g.Subitens)).Select(static i => i.DadoCodigo)
                    .Concat(copia.Derivacoes.Select(static d => d.CodigoDado)),
                CondicoesDaCopia(formulario, copia),
                copia.Derivacoes.SelectMany(static d => d.CodigosContribuidos)));

    private static IEnumerable<(string Dado, JsonElement Valor)> CondicoesDaCopia(FormularioSelecionado formulario, PartesResolvidas copia) =>
        formulario.Itens.Itens.SelectMany(static i => i.Condicoes)
            .Concat(formulario.Grupos.Grupos.SelectMany(static g => g.Condicoes))
            .Concat(formulario.Paginas.Montadas.SelectMany(static e => e.Condicoes))
            .Concat(copia.Termos.SelectMany(static t => t.Condicoes))
            .Select(static c => (c.Dado, c.Valor))
            .Concat(copia.Derivacoes.SelectMany(static d => d.Regras).SelectMany(static r => r.Condicoes).Select(static c => (c.Dado, c.Valor)));

    private PlanoDaAplicacaoDoModelo NovoPlano(
        ConteudoDoModeloInput conteudo,
        FormularioSelecionado formulario,
        TermosSelecionados termos,
        PartesResolvidas copia,
        ContextoDoCatalogo contexto) =>
        new(
            new CopiaDeModeloDeFormulario(
                formularioDoProcesso.Codigo, new(conteudo.Titulo, formulario.Paginas.Montadas, formulario.Itens.Itens, formulario.Grupos.Grupos,
                copia.Termos), copia.Derivacoes, new ModeloDeOrigem(modelo.Id, modelo.Codigo, modelo.Nome))
            { CatalogoDosDados = CatalogoDosDadosCitadosDoVivo.De(contexto.Dados.Values) },
            IndicesDaCopia(formulario, termos, copia),
            _relatorio,
            contexto);

    private static IndicesNoModelo IndicesDaCopia(FormularioSelecionado formulario, TermosSelecionados termos, PartesResolvidas copia) =>
        new(
            IndicesPresentes(formulario.Itens.Entradas.Select(static i => i.DadoCodigo), formulario.Itens.IndicesNoModelo, formulario.Itens.Itens.Select(static i => i.DadoCodigo)),
            IndicesPresentes(formulario.Grupos.Entradas.Select(static g => g.Codigo), formulario.Grupos.IndicesNoModelo, formulario.Grupos.Grupos.Select(static g => g.Codigo)),
            IndicesPresentes(termos.Entradas.Select(static t => t.Codigo), termos.IndicesNoModelo, copia.Termos.Select(static t => t.Codigo)));

    private static List<int?> IndicesPresentes(IEnumerable<string?> entradas, List<int?> indices, IEnumerable<string> presentes)
    {
        HashSet<string> codigos = new(presentes, StringComparer.Ordinal);
        return [.. entradas.Select((codigo, i) => (codigo, i)).Where(p => p.codigo is not null && codigos.Contains(p.codigo))
            .Select(p => indices[p.i])];
    }

    private sealed record PartesResolvidas(
        List<ConfiguracaoDerivacaoDado> Derivacoes, List<TermoExigidoFormulario> Termos, List<FieldError> Recusas, IReadOnlySet<string> DadosRecusados);
}
