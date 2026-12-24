namespace Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O resumo da votação de um cadastro da lista, sem o sentido de voto algum.</summary>
/// <param name="Situacao">Em que ponto está a votação.</param>
/// <param name="Faltam">Quantos votos faltam para o número que a banca exige.</param>
/// <param name="EuVotei">Se quem consulta já votou na votação atual.</param>
public sealed record VotacaoNaListaDto(CodigoComRotulo<SituacaoDaVotacao> Situacao, int Faltam, bool EuVotei);
