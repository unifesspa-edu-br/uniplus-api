namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>A banca que a unidade acrescenta a uma análise.</summary>
/// <param name="Nome">O nome da banca, obrigatório, com até 100 caracteres.</param>
/// <param name="Local">O local a guardar no cadastro da banca, com até 300 caracteres; opcional.</param>
/// <param name="PeriodosDeTrabalho">Os períodos em que a banca trabalha; opcionais.</param>
/// <param name="CopiarComposicaoDe">
/// A banca da mesma análise de que se copiam as pessoas, com a mesma função; elas ficam por confirmar na banca nova. Omitida, a banca
/// começa sem ninguém.
/// </param>
public sealed record CadastrarBancaRequest(
    string? Nome, string? Local, IReadOnlyList<PeriodoDeTrabalhoRequest?>? PeriodosDeTrabalho, Guid? CopiarComposicaoDe)
{
    internal DadosDoCadastroDaBanca ParaDados() => new(Nome, Local, PeriodoDeTrabalhoRequest.Informados(PeriodosDeTrabalho));
}
