namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// A reconferência dos itens ao congelar, num só lote (ADR-0125): primeiro o conjunto básico do formulário que o guarda
/// (item sem cadastro no catálogo, seção e páginas, estrutura final) e depois as cópias do catálogo dos itens do autor.
/// Os itens básicos que o conjunto substitui ficam de fora da conferência das cópias, porque a cópia antiga deles sai.
/// </summary>
internal static class ReconferenciaDosItensAoCongelar
{
    public static Result<CopiasConferidas> Conferir(
        ProcessoSeletivo processo, CatalogoVivo catalogo, IReadOnlySet<string>? dadosJaColetados, ConfiguracaoDeclarada? conferida = null, ListasVaziasJaGravadas? listas = null)
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(processo, catalogo.Dados, catalogo.DescricoesDasModalidades).ComListasJaGravadas(listas ?? ListasVaziasJaGravadas.Nenhuma);
        ConjuntoBasicoReconferido conjunto = ReconferenciaDoConjuntoBasico.Reconferir(processo, contexto, dadosJaColetados, conferida);
        Result<CopiasConferidas> copias = ReconferenciaDasCopiasDoItem.Conferir(
            processo, catalogo.Dados, dadosJaColetados, catalogo.DescricoesDasModalidades, conjunto.Substituidos, listas);
        List<FieldError> recusas = [.. conjunto.Recusas, .. copias.Errors];
        return recusas.Count > 0
            ? Result<CopiasConferidas>.ValidationFailure(recusas)
            : Result<CopiasConferidas>.Success(copias.Value! with { ConjuntoBasico = conjunto.Conjunto });
    }
}
