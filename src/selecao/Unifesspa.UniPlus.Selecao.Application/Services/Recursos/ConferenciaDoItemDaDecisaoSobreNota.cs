namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDoItemDaDecisaoSobreNota
{
    internal static DomainError? Conferir(ConfiguracaoPublicada configuracao, Guid produtoId) =>
        ConferenciaDaConfiguracaoDoCalculo.Conferir(configuracao, produtoId).Recusas
            .FirstOrDefault(static e => e.Code == CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao);
}
