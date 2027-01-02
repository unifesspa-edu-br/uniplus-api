namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a leitura dos formulários consulta: os cadastros citados, as fases que a leitura adotou, o cronograma que elas formam e os códigos repetidos.</summary>
internal sealed record ContextoDaLeituraDaColeta(
    CadastrosCitadosNoDocumento Cadastros, FasesLidas Fases, CronogramaDoProcesso Cronograma, RepeticoesNaColeta Repeticoes);

/// <summary>
/// Um formulário lido do documento: o formulário que a leitura adotou, ou <see langword="null"/> quando a recusou, a posição dele na lista
/// enviada, o código, as recusas do próprio formulário e das páginas, no campo relativo a ele e na forma do documento, e as partes lidas
/// dele, inclusive as páginas. O formulário recusado mostra as recusas das partes, mas nenhuma delas entra na declaração.
/// </summary>
internal sealed record FormularioLido(
    FormularioProcesso? Formulario,
    int PosicaoNoDocumento,
    string? Codigo,
    IReadOnlyList<FieldError> Recusas,
    IReadOnlyList<ItemLido> Itens,
    IReadOnlyList<GrupoLido> Grupos,
    IReadOnlyList<TermoLido> Termos,
    IReadOnlyList<PaginaLida> Paginas)
{
    /// <summary>O formulário que a leitura recusou ou cortou: o que o cita não ganha causa nova, e as partes dele não são declaradas.</summary>
    internal bool Recusado => Formulario is null;

    /// <summary>
    /// Se o que o formulário pede pode ser respondido na inscrição. Não pode quando o documento o declara facultativo ou o liga a uma fase
    /// adotada que não coleta a inscrição; a fase recusada, ausente ou que o documento não tem não permite saber, e vale como possível.
    /// </summary>
    internal required bool PodeSerDaInscricao { get; init; }
}

/// <summary>
/// Lê um formulário pelas fábricas do domínio e acumula as recusas independentes, na ordem em que orientam: o código, a fase pela chave, o
/// que o formulário declara, o título, a repetição do código, as páginas e a estrutura delas, e depois os itens, os grupos e os termos. A
/// fase que a leitura recusou corta o formulário sem causa nova, porque a causa é a da fase. O formulário só é criado com tudo conferido; as
/// partes são lidas mesmo com o formulário recusado.
/// </summary>
internal static class LeituraDeUmFormulario
{
    /// <summary>Lê o formulário e devolve o contexto com os códigos dos dados dele já registrados, quando a leitura o adotou.</summary>
    internal static (FormularioLido Lido, ContextoDaLeituraDaColeta Depois) Ler(FormularioNoDocumento formulario, ContextoDaLeituraDaColeta contexto)
    {
        PaginaLida[] paginas = LeituraDasPaginasDoFormulario.Ler(formulario.Paginas);
        DadosDoFormulario dados = DadosDoFormulario.Ler(formulario, contexto, paginas);
        FormularioProcesso? adotado = dados.Criar(formulario, contexto.Cronograma, paginas);
        string caminho = $"formularios[{formulario.PosicaoNoDocumento}]";
        ContextoDaLeituraDaColeta depois = adotado is null ? contexto : contexto with { Repeticoes = contexto.Repeticoes.ComOsDadosDoFormularioAdotado(formulario) };

        ItemLido[] itens = [.. formulario.Itens.Select(item => LeituraDosItensColetados.Ler(item, contexto.Cadastros, adotado, depois.Repeticoes.Da(PartesRecusadasDaColeta.DoItem(caminho, item.PosicaoNoDocumento))))];
        GrupoLido[] grupos = [.. formulario.Grupos.Select(grupo => LeituraDosGruposColetados.Ler(grupo, contexto.Cadastros, adotado, depois.Repeticoes, PartesRecusadasDaColeta.DoGrupo(caminho, grupo.PosicaoNoDocumento)))];
        TermoLido[] termos = [.. formulario.Termos.Select(termo => LeituraDosTermosExigidos.Ler(termo, contexto.Cadastros, adotado, depois.Repeticoes.Da(PartesRecusadasDaColeta.DoTermo(caminho, termo.PosicaoNoDocumento))))];

        return (new(adotado, formulario.PosicaoNoDocumento, formulario.Codigo, dados.RecusasComAsPaginas(paginas), itens, grupos, termos, paginas)
        { PodeSerDaInscricao = PodeSerDaInscricao(formulario, contexto.Fases) }, depois);
    }

    private static bool PodeSerDaInscricao(FormularioNoDocumento formulario, FasesLidas fases)
    {
        Guid? fase = formulario.FaseChave is { } chave ? ParteCitadaNoDocumento.De(chave, fases).Id : null;
        return formulario.Obrigatorio != false && !fases.Fases.Any(adotada => adotada.Id == fase && !adotada.ColetaInscricao);
    }
}
