namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Cadastra outra banca numa análise, com as regras que o edital publica para a primeira banca dela.</summary>
/// <param name="Lugar">A análise.</param>
/// <param name="Dados">O nome, o local e os períodos de trabalho da banca nova.</param>
/// <param name="CopiarComposicaoDe">A banca da mesma análise de que se copiam as pessoas; nula para a banca nascer sem ninguém.</param>
public sealed record CadastrarBancaCommand(
    LugarDaAnalise Lugar, DadosDoCadastroDaBanca Dados, Guid? CopiarComposicaoDe) : ICommand<Result<BancaCadastradaDto>>;
