namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Bancas;

internal sealed record BancaMontada<TBanca>(TBanca Banca, ConferenciaDaBancaDeclarada Conferencia);
