namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Substitui o nome, o local e os períodos de trabalho de uma banca; o que não é informado se apaga.</summary>
/// <param name="Banca">A banca, do edital ou cadastrada pela unidade.</param>
/// <param name="Dados">Os dados novos, por inteiro.</param>
/// <param name="Precondicao">A revisão que a unidade leu antes de mudar.</param>
public sealed record AlterarCadastroDaBancaCommand(
    BancaNoLugar Banca, DadosDoCadastroDaBanca Dados, PrecondicaoIfMatch Precondicao) : ICommand<Result<RevisaoDoRegistro>>;
