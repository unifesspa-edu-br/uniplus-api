namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Quantos votos há em uma função da banca, sem dizer de quem são nem o sentido deles.</summary>
/// <param name="Funcao">A função do lugar por onde se vota.</param>
/// <param name="Registrados">Os votos que contam.</param>
/// <param name="Faltam">Os lugares que têm quem vote por eles e ainda não votaram; zero depois do encerramento.</param>
public sealed record VotosDaFuncao(FuncaoNaBanca Funcao, int Registrados, int Faltam);
