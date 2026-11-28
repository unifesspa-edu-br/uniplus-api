namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;

using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Converte o <see cref="EnderecoGeoInput"/> do payload no value object
/// <see cref="ReferenciaEnderecoGeo"/>, carimbando server-side o instante do
/// display cache (ADR-0090/ADR-0096). A validação de formato é delegada ao VO.
/// </summary>
public static class EnderecoGeoInputMapping
{
    public static Result<ReferenciaEnderecoGeo> ParaReferencia(this EnderecoGeoInput input, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(input);
        return ReferenciaEnderecoGeo.Criar(input.ParaDados(), agora);
    }

    private static DadosDoEndereco ParaDados(this EnderecoGeoInput input) =>
        new DadosDoEndereco
        {
            Cep = input.Cep,
            Logradouro = input.Logradouro,
            Numero = input.Numero,
            Complemento = input.Complemento,
            Bairro = input.Bairro,
            Distrito = input.Distrito,
        }.ComACidadeEAResolucao(input);

    private static DadosDoEndereco ComACidadeEAResolucao(this DadosDoEndereco dados, EnderecoGeoInput input) =>
        dados with
        {
            CidadeCodigoIbge = input.Cidade?.CodigoIbge,
            CidadeNome = input.Cidade?.Nome,
            CidadeUf = input.Cidade?.Uf,
            Latitude = input.Latitude,
            Longitude = input.Longitude,
            NivelResolucao = input.NivelResolucao,
            Origem = input.Origem,
        };

    /// <summary>
    /// Resolve o endereço a persistir a partir do payload: ausente vira
    /// <see langword="null"/>; presente é validado e carimbado com
    /// <paramref name="agora"/>. Na atualização, preserva o instante do display
    /// cache de <paramref name="existente"/> quando o conteúdo não muda (espelha a
    /// semântica de re-carimbo da cidade). Retorna o erro de domínio na falha de
    /// formato, sem lançar.
    /// </summary>
    public static (DomainError? Error, ReferenciaEnderecoGeo? Endereco) Resolver(
        EnderecoGeoInput? input,
        ReferenciaEnderecoGeo? existente,
        DateTimeOffset agora)
    {
        if (input is null)
        {
            return (null, null);
        }

        Result<ReferenciaEnderecoGeo> resultado = input.ParaReferencia(agora);

        return resultado.IsFailure
            ? (resultado.Error, null)
            : (null, existente is not null && resultado.Value!.ConteudoEquivale(existente) ? existente : resultado.Value);
    }
}
