namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

/// <summary>Monta, por pessoa, os dados calculados que a etapa analisa, com o nome e a descrição da versão que a chamada segue.</summary>
internal static class DadosCalculadosDoCadastro
{
    internal static IReadOnlyList<DadosCalculadosDaPessoaDto> Montar(ConfiguracaoVigente versao, DadosAnalisadosLidos lidos)
    {
        DadosDaVersao daVersao = DadosDaVersao.DosFormularios(versao.Lida, []);
        return [.. lidos.Calculados.Select(calculados => new DadosCalculadosDaPessoaDto(
                calculados.Pessoa is { } pessoa ? new(pessoa.OcorrenciaId, lidos.Rotulos[pessoa]) { GrupoCodigo = pessoa.Grupo } : null,
                lidos.ComoAparecem(ItensDaInscricao.Derivados(calculados.Valores, daVersao))))
            .Where(static daPessoa => daPessoa.Itens.Count > 0)];
    }
}
