namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O julgamento, com o processo e a banca travados, a pessoa que atua nele e a versão do edital que o rege.</summary>
internal sealed record AtoNoJulgamento(JulgamentoDeRecurso Julgamento, AtuacaoNoJulgamento Atuacao, int NumeroDaVersaoRegente);
