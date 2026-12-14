namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Bancas;

internal sealed record FasesMontadas(List<FaseCronograma> Fases, ConferenciasDasBancasPorChave Conferencias);
