namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A modalidade da convocação com o nome que ela tem na versão da configuração que a chamada segue, ou o código quando ela não a oferece.</summary>
internal static class ModalidadesDaVersao
{
    internal static ModalidadeDoCadastroDto Projetar(ConfiguracaoVigente versao, string codigo)
    {
        ModalidadeSelecionada? modalidade = versao.Configuracao.Vagas.DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades)
            .FirstOrDefault(oferecida => string.Equals(oferecida.Codigo, codigo, StringComparison.Ordinal));
        return new(codigo, modalidade?.Nome ?? codigo);
    }
}
