namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O julgamento, com o processo e a banca travados, e a pessoa que atua nele.</summary>
internal sealed record AtoNoJulgamento(JulgamentoDeRecurso Julgamento, AtuacaoNoJulgamento Atuacao);
