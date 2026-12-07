namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O conjunto básico recopiado, se o formulário que o guarda difere do código, e as recusas da conferência dele. Sem
/// conjunto, nada do formulário muda.
/// </summary>
internal sealed record ConjuntoBasicoReconferido(
    ConjuntoBasicoRecopiado? Conjunto, IReadOnlySet<DadoColetado> Substituidos, IReadOnlyList<FieldError> Recusas)
{
    internal static ConjuntoBasicoReconferido SemMudanca() => new(null, new HashSet<DadoColetado>(), []);

    internal static ConjuntoBasicoReconferido Recusado(IEnumerable<FieldError> recusas, IReadOnlySet<DadoColetado> substituidos) =>
        new(null, substituidos, [.. recusas]);
}

/// <summary>
/// Ao congelar, o formulário que guarda o conjunto básico recebe o conjunto como o código o define hoje: os itens, a
/// ordem e os rótulos da seção reservada vêm do código, nunca do rascunho. Esta conferência não muda o processo: refaz o
/// conjunto a partir do que está gravado, confere a estrutura e os códigos do formulário como ficaria, e
/// devolve o conjunto para o agregado aplicar. As recusas saem na ordem: cadastro e coletabilidade do item que entra no
/// formulário (interrompe a conferência da estrutura), conferência de cada item montado, seção e páginas (interrompe a
/// estrutura final) e estrutura final. As citações são conferidas após a recópia. O item que já está no formulário e deixou de ser coletável não é reconferido:
/// a verificação de coletabilidade adiante dá a causa.
/// </summary>
internal static class ReconferenciaDoConjuntoBasico
{
    private static readonly IReadOnlySet<string> Nenhum = new HashSet<string>(StringComparer.Ordinal);

    /// <param name="conferida">A declaração com a origem do documento, para saber o que a leitura recusou; sem ela, a do processo.</param>
    public static ConjuntoBasicoReconferido Reconferir(
        ProcessoSeletivo processo, ContextoDoCatalogo contexto, IReadOnlySet<string>? dadosJaColetados, ConfiguracaoDeclarada? conferida = null)
    {
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        FormularioProcesso? formulario = configuracao.Coleta.Formularios.FirstOrDefault(f => ConjuntoBasicoNaInscricao.Guarda(configuracao, f.Declarado));
        if (formulario is null)
        {
            return ConjuntoBasicoReconferido.SemMudanca();
        }

        int posicao = PosicaoNoDocumento(processo, formulario);

        return FormularioComParteRecusadaNaLeitura(conferida ?? configuracao, posicao)
            ? ConjuntoBasicoReconferido.SemMudanca()
            : Reconferir(processo, configuracao, formulario, contexto, dadosJaColetados ?? Nenhum, posicao);
    }

    // O dado que a leitura tirou do formulário (o repetido em outro, por exemplo) não está no processo: reconferir o conjunto o poria de
    // volta e repetiria a recusa que a leitura já deu. O conjunto só se reconfere sobre o formulário de que a leitura não recusou parte alguma (itens, grupos, páginas ou termos).
    private static bool FormularioComParteRecusadaNaLeitura(ConfiguracaoDeclarada declaracao, int posicao) =>
        declaracao.Origem.TemParteRecusadaEm("formularios") || declaracao.Origem.PartesRecusadasDe($"formularios[{posicao}]").Count > 0;

    // A posição que o documento dá ao formulário: a mesma de ItensDoFormularioNoDocumento.
    private static int PosicaoNoDocumento(ProcessoSeletivo processo, FormularioProcesso formulario) =>
        processo.Formularios.Index().First(f => f.Item.Id == formulario.Id).Index;

    private static ConjuntoBasicoReconferido Reconferir(
        ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, ContextoDoCatalogo contexto,
        IReadOnlySet<string> dadosJaColetados, int posicao)
    {
        (IReadOnlyList<DadoColetadoInput> itens, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<PaginaDoFormularioInput> paginas) =
            ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(
                EntradasDoFormulario.Itens(processo, formulario), EntradasDoFormulario.Grupos(processo, formulario), EntradasDoFormulario.Paginas(formulario));
        ItensBasicosMontados montados = MontarOsBasicos(processo, configuracao, formulario, contexto, dadosJaColetados, itens, posicao);
        if (montados.ContinuaNaoColetavel)
        {
            return ConjuntoBasicoReconferido.SemMudanca();
        }

        return montados.RecusasDoCadastro.Count > 0
            ? ConjuntoBasicoReconferido.Recusado(montados.RecusasDoCadastro, PlanoDoConjuntoBasico.Substituidos(configuracao, formulario))
            : Planejar(configuracao, Montar(formulario, itens, grupos, paginas, montados.Itens, contexto), montados.RecusasDosItens, dadosJaColetados, posicao);
    }

    private static ItensBasicosMontados MontarOsBasicos(
        ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, ContextoDoCatalogo contexto,
        IReadOnlySet<string> dadosJaColetados, IReadOnlyList<DadoColetadoInput> itens, int posicao)
    {
        HashSet<string> noFormulario = [.. configuracao.Coleta.Itens.Where(i => i.FormularioId == formulario.Id).Select(static i => i.DadoCodigo)];
        return new MontagemDosItensBasicos(processo, contexto, dadosJaColetados, noFormulario, posicao)
            .Montar(itens.Where(static i => ConjuntoBasicoDaInscricao.Dados.Contains(i.DadoCodigo)));
    }

    private static ConjuntoBasicoReconferido Planejar(
        ConfiguracaoDeclarada configuracao, ConjuntoBasicoRecopiado conjunto, IReadOnlyList<FieldError> recusasDosItens,
        IReadOnlySet<string> dadosJaColetados, int posicao) =>
        PlanoDoConjuntoBasico.Planejar(configuracao, conjunto) is { SemMudanca: false } plano
            ? Conferir(configuracao, plano, recusasDosItens, dadosJaColetados, posicao)
            : ConjuntoBasicoReconferido.SemMudanca();

    private static ConjuntoBasicoRecopiado Montar(
        FormularioProcesso formulario,
        IReadOnlyList<DadoColetadoInput> itens,
        IReadOnlyList<GrupoColetadoInput> grupos,
        IReadOnlyList<PaginaDoFormularioInput> paginas,
        IReadOnlyList<DadoColetado> basicos, ContextoDoCatalogo contexto)
    {
        PaginaDoFormularioInput secao = paginas.Single(static p => DaSecao(p.Codigo));
        return new ConjuntoBasicoRecopiado(
            formulario.Codigo,
            basicos,
            itens.Where(static i => !ConjuntoBasicoDaInscricao.Dados.Contains(i.DadoCodigo)).ToDictionary(static i => i.DadoCodigo, static i => i.Ordem.GetValueOrDefault(), StringComparer.Ordinal),
            grupos.ToDictionary(static g => g.Codigo, static g => g.Ordem.GetValueOrDefault(), StringComparer.Ordinal),
            EscritaDasPaginasDoFormulario.Ler([secao]).Montadas[0],
            paginas.Where(static p => !DaSecao(p.Codigo)).ToDictionary(static p => p.Codigo, static p => p.Ordem.GetValueOrDefault(), StringComparer.Ordinal),
            CatalogoDosDadosCitadosDoVivo.De(contexto.Dados.Values));
    }

    private static ConjuntoBasicoReconferido Conferir(
        ConfiguracaoDeclarada configuracao, PlanoDoConjuntoBasico plano, IReadOnlyList<FieldError> recusasDosItens,
        IReadOnlySet<string> dadosJaColetados, int posicao)
    {
        List<FieldError> recusas = [.. recusasDosItens, .. plano.RecusasDasPaginas(configuracao).Select(e => NaListaDoFormulario(e, posicao))];
        if (recusas.Count == recusasDosItens.Count)
        {
            recusas.AddRange(plano.RecusasDaEstruturaFinal(configuracao).Errors.Select(e => NaListaDoFormulario(e, posicao)));
            recusas.AddRange(plano.ConferirRemocoes(dadosJaColetados));
        }

        return new ConjuntoBasicoReconferido(plano.Conjunto, plano.ItensSubstituidos, recusas);
    }

    // A estrutura final ainda não existe no documento: a recusa com campo aponta a lista do formulário, e não uma posição que ele não tem.
    private static FieldError NaListaDoFormulario(FieldError erro, int posicao) =>
        string.IsNullOrEmpty(erro.Field)
            ? erro
            : erro with { Field = $"formularios[{posicao}].{(erro.Field.StartsWith("paginas", StringComparison.Ordinal) ? "paginas" : "itens")}" };

    private static bool DaSecao(string? pagina) => string.Equals(pagina, ConjuntoBasicoDaInscricao.CodigoDaSecao, StringComparison.Ordinal);
}
