namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A versão do termo como o catálogo a tem, na forma que o processo congela; uma só montagem para a tela e para o documento.</summary>
internal static class VersaoDoTermoNoCatalogo
{
    internal static VersaoTermoEscolhida Escolhida(VersaoTermoConsentimentoView versao)
    {
        ArgumentNullException.ThrowIfNull(versao);

        return new(versao.TermoId, versao.VersaoId, versao.Codigo, versao.Numero, versao.Nome, versao.Texto, versao.BaseLegal, versao.FormaAceite, versao.Hash);
    }
}
