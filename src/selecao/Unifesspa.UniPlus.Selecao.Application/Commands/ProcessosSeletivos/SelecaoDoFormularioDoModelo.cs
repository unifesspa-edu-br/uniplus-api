namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Coleta;
using Domain.ProcessosSeletivos.Edicao;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ProcessosSeletivos.Referencias;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Copia do modelo os itens, os grupos e as páginas do formulário pelos mesmos resolvedores da escrita
/// direta. O que o catálogo mudou depois da composição do modelo sai da cópia e volta no relatório; o dado
/// desativado que o processo já vincula não é vínculo novo e continua (ADR-0136). O dado que outro
/// formulário já coleta segue o par de formulários, porque só os da inscrição são citáveis pelos outros
/// (UNI-REQ-0144): o formulário da inscrição só puxa o dado de formulário que não é da inscrição, e o que já está
/// num formulário da inscrição sai da cópia, em qualquer formulário.
/// </summary>
internal sealed class SelecaoDoFormularioDoModelo
{
    private readonly ProcessoSeletivo _processo;
    private readonly FormularioProcesso _formulario;
    private readonly ContextoDoCatalogo _contexto;
    private readonly RelatorioDaAplicacaoDoModelo _relatorio;
    private readonly IReadOnlySet<string> _vinculados;
    private readonly bool _guardaOConjuntoBasico;
    private readonly bool _coletaAInscricao;
    private readonly HashSet<Guid> _formulariosDaInscricao;

    public SelecaoDoFormularioDoModelo(
        ProcessoSeletivo processo, FormularioProcesso formulario, ContextoDoCatalogo contexto, RelatorioDaAplicacaoDoModelo relatorio)
    {
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        _processo = processo;
        _formulario = formulario;
        _contexto = contexto;
        _relatorio = relatorio;
        _vinculados = ReferenciasVivas.Vinculos(configuracao).Dados;
        _guardaOConjuntoBasico = ConjuntoBasicoNaInscricao.Guarda(configuracao, formulario.Declarado);
        _coletaAInscricao = configuracao.EhDaInscricao(formulario.Declarado);
        _formulariosDaInscricao = [.. configuracao.DaInscricao().Select(static f => f.Id)];
    }

    /// <summary>Copia as partes do formulário; as recusas vêm já na posição do modelo.</summary>
    public FormularioSelecionado Copiar(ConteudoDoModeloInput conteudo)
    {
        ConteudoDoModeloInput conteudoFinal = _guardaOConjuntoBasico ? ComConjuntoBasico(conteudo) : conteudo;
        ItensSelecionados itens = CopiarItens(conteudoFinal.Itens ?? [], conteudo.Itens ?? []);
        GruposSelecionados grupos = CopiarGrupos(conteudoFinal.Grupos ?? [], conteudo.Grupos ?? []);
        PaginasDoFormularioLidas paginas = EscritaDasPaginasDoFormulario.Ler(conteudoFinal.Paginas ?? []);
        List<int?> indicesDasPaginas = Posicoes(conteudoFinal.Paginas ?? [], conteudo.Paginas ?? [], static p => p.Codigo);
        IEnumerable<FieldError> recusasDasPaginas = paginas.Erros
            .Concat(EscritaDasPaginasDoFormulario.ConferirExibicoes(paginas, _contexto))
            .Select(e => PosicaoNoModelo.NoModelo(e, "paginas", indicesDasPaginas));
        return new FormularioSelecionado(itens, grupos, paginas, conteudoFinal.Paginas ?? [], [.. itens.Recusas, .. grupos.Recusas, .. recusasDasPaginas]);
    }

    // O conteúdo do modelo foi conferido quando gravado, por isso a complementação não recusa.
    private static ConteudoDoModeloInput ComConjuntoBasico(ConteudoDoModeloInput conteudo)
    {
        (IReadOnlyList<DadoColetadoInput> itens, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<PaginaDoFormularioInput> paginas) =
            ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(conteudo.Itens ?? [], conteudo.Grupos ?? [], conteudo.Paginas ?? []);
        return conteudo with { Itens = itens, Grupos = grupos, Paginas = paginas };
    }

    private ItensSelecionados CopiarItens(IReadOnlyList<DadoColetadoInput> itensDoModelo, IReadOnlyList<DadoColetadoInput> gravados)
    {
        List<int?> posicoes = Posicoes(itensDoModelo, gravados, static i => i.DadoCodigo);
        List<int?> indices = [];
        List<DadoColetadoInput> aCopiar = [];
        for (int i = 0; i < itensDoModelo.Count; i++)
        {
            if (ItemEntraNaCopia(itensDoModelo[i]))
            {
                indices.Add(posicoes[i]);
                aCopiar.Add(itensDoModelo[i]);
            }
        }

        (List<DadoColetado> itens, List<FieldError> errosDosItens, _) = EscritaDosItens.Resolver(LeituraDosItensDoFormulario.Ler(aCopiar, _contexto), _contexto);
        return new ItensSelecionados(itens, indices, aCopiar, [.. errosDosItens.Select(e => PosicaoNoModelo.NoModelo(e, "itens", indices))]);
    }

    private static List<int?> Posicoes<T>(IReadOnlyList<T> completos, IReadOnlyList<T> gravados, Func<T, string?> codigo)
    {
        Dictionary<string, Queue<int>> posicoes = new(StringComparer.Ordinal);
        Queue<int> semCodigo = new();
        for (int i = 0; i < gravados.Count; i++)
        {
            if (codigo(gravados[i]) is not { } chave) semCodigo.Enqueue(i);
            else
            {
                if (!posicoes.TryGetValue(chave, out Queue<int>? indices)) posicoes[chave] = indices = new();
                indices.Enqueue(i);
            }
        }

        return [.. completos.Select(parte => ProximaPosicao(codigo(parte), posicoes, semCodigo))];
    }

    private static int? ProximaPosicao(string? codigo, Dictionary<string, Queue<int>> posicoes, Queue<int> semCodigo)
    {
        Queue<int>? indices = codigo is null ? semCodigo : posicoes.GetValueOrDefault(codigo);
        return indices is { Count: > 0 } ? indices.Dequeue() : null;
    }

    private bool ItemEntraNaCopia(DadoColetadoInput item)
    {
        if (DescarteDoCampo(item.DadoCodigo, ConferenciaNoCatalogo.EhColetavel) is { } motivo)
        {
            _relatorio.Descartados.Add(new ParteDescartadaDto(ParteDoModelo.Item, item.DadoCodigo, motivo));
            return false;
        }

        return DecidirCopiaEntreFormularios(item);
    }

    private bool DecidirCopiaEntreFormularios(DadoColetadoInput item)
    {
        DadoColetado? emOutro = _processo.DadosColetados.FirstOrDefault(f => f.DadoCodigo == item.DadoCodigo && f.FormularioId != _formulario.Id);
        return emOutro is null || CopiaODadoDeOutroFormulario(item.DadoCodigo, emOutro);
    }

    private bool CopiaODadoDeOutroFormulario(string dadoCodigo, DadoColetado emOutro)
    {
        if (emOutro.FormularioId is { } formularioDoDado && _formulariosDaInscricao.Contains(formularioDoDado))
        {
            _relatorio.Mantidos.Add(dadoCodigo);
            return false;
        }

        if (_coletaAInscricao)
        {
            _relatorio.Trazidos.Add(dadoCodigo);
        }

        return true;
    }

    // O grupo com campo que o catálogo mudou sai da cópia inteiro: a ocorrência sem o campo seria outra
    // lista que o modelo não compôs.
    private GruposSelecionados CopiarGrupos(IReadOnlyList<GrupoColetadoInput> gruposDoModelo, IReadOnlyList<GrupoColetadoInput> gravados)
    {
        List<int?> posicoes = Posicoes(gruposDoModelo, gravados, static g => g.Codigo);
        List<int?> indices = [];
        List<GrupoColetadoInput> aCopiar = [];
        for (int i = 0; i < gruposDoModelo.Count; i++)
        {
            if (GrupoEntraNaCopia(gruposDoModelo[i]))
            {
                indices.Add(posicoes[i]);
                aCopiar.Add(gruposDoModelo[i]);
            }
        }

        (List<GrupoColetado> grupos, List<FieldError> errosDosGrupos, _) = EscritaDosItens.ResolverGrupos(LeituraDosItensDoFormulario.LerGrupos(aCopiar, _contexto), _contexto);
        return new GruposSelecionados(grupos, indices, aCopiar, [.. errosDosGrupos.Select(e => PosicaoNoModelo.NoModelo(e, "grupos", indices))]);
    }

    private bool GrupoEntraNaCopia(GrupoColetadoInput grupo)
    {
        string? motivo = (grupo.Subitens ?? [])
            .Select(s => DescarteDoCampo(s?.DadoCodigo, ConferenciaNoCatalogo.EhColetavelEmGrupo))
            .FirstOrDefault(static m => m is not null);
        if (motivo is null)
        {
            return true;
        }

        _relatorio.Descartados.Add(new ParteDescartadaDto(ParteDoModelo.Grupo, grupo.Codigo, motivo));
        return false;
    }

    // O motivo de o campo — item ou campo de grupo, conforme o critério de coleta — sair da cópia. O dado
    // desativado que o processo já vincula não é vínculo novo e fica.
    private string? DescarteDoCampo(string? dadoCodigo, Func<DadoDoCatalogo, bool> coletavel)
    {
        if (dadoCodigo is null || !_contexto.DadosDasRegras.TryGetValue(dadoCodigo, out DadoDoCatalogo? dado) || !coletavel(dado))
        {
            return MotivoDoDescarte.DadoNaoColetavel;
        }

        return dado.Ativo || _vinculados.Contains(dadoCodigo) ? null : MotivoDoDescarte.DadoDesativado;
    }
}

/// <summary>Os itens que entram na cópia, o índice de cada um no modelo, a entrada que os originou e as recusas.</summary>
internal sealed record ItensSelecionados(
    List<DadoColetado> Itens, List<int?> IndicesNoModelo, List<DadoColetadoInput> Entradas, List<FieldError> Recusas);

/// <summary>Os grupos que entram na cópia, o índice de cada um no modelo, a entrada que os originou e as recusas.</summary>
internal sealed record GruposSelecionados(
    List<GrupoColetado> Grupos, List<int?> IndicesNoModelo, List<GrupoColetadoInput> Entradas, List<FieldError> Recusas);

/// <summary>As partes do formulário copiadas do modelo e as recusas de todas elas, na ordem de avaliação.</summary>
internal sealed record FormularioSelecionado(ItensSelecionados Itens, GruposSelecionados Grupos, PaginasDoFormularioLidas Paginas, IReadOnlyList<PaginaDoFormularioInput> EntradasDasPaginas, List<FieldError> Recusas);
