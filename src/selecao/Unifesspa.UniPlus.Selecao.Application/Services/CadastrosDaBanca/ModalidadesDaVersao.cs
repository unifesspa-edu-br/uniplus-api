namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

/// <summary>A modalidade da convocação com o nome que ela tem na versão da configuração que a chamada segue, ou o código quando ela não a oferece.</summary>
internal static class ModalidadesDaVersao
{
    internal static ModalidadeDoCadastroDto Projetar(ConfiguracaoVigente versao, string codigo) =>
        new(codigo, versao.Configuracao.Vagas.NomeDaModalidade(codigo));
}
