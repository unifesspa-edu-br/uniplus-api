namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Encerra uma banca, do edital ou cadastrada pela unidade, que não tem ninguém sem resultado.</summary>
public sealed record EncerrarBancaCommand(BancaNoLugar Banca) : ICommand<Result>;
