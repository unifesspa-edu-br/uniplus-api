namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>O cadastro inteiro de uma banca, que substitui o atual.</summary>
/// <param name="Nome">O nome da banca, obrigatório, com até 100 caracteres.</param>
/// <param name="Local">O local a guardar no cadastro da banca, com até 300 caracteres; omitido ou nulo, apaga o que havia.</param>
/// <param name="PeriodosDeTrabalho">Os períodos em que a banca trabalha; omitidos ou nulos, apagam-se todos.</param>
public sealed record AlterarCadastroDaBancaRequest(string? Nome, string? Local, IReadOnlyList<PeriodoDeTrabalhoRequest?>? PeriodosDeTrabalho)
{
    internal DadosDoCadastroDaBanca ParaDados() => new(Nome, Local, PeriodoDeTrabalhoRequest.Informados(PeriodosDeTrabalho));
}
