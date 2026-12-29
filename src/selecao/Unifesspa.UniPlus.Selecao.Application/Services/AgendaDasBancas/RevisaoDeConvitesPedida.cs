namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed record RevisaoDeConvitesPedida(SessaoParaReconciliarConvites Sessao, FinalidadeDosConvitesDaSessao Finalidade,
    long RevisaoEsperada, long RevisaoDosConvidados);
