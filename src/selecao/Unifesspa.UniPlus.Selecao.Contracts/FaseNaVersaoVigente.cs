namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>A fase publicada e as ofertas de curso do processo na mesma versão.</summary>
/// <param name="Chave">Identifica a fase entre versões.</param>
/// <param name="OrganizadaEmChamadas">Se a fase publica chamadas.</param>
/// <param name="VersaoConfiguracaoId">A versão lida.</param>
/// <param name="Ofertas">As ofertas de curso da versão.</param>
/// <param name="DadoDeElegibilidadeDoFada">
/// O código do dado que decide quem recebe o FADA na versão; nulo quando o processo não tem o acréscimo ou não cita o dado.
/// </param>
/// <param name="AlgumDocumentoDependeDoVinculo">
/// Se algum documento dos formulários obrigatórios da fase depende do vínculo ativo de graduação da pessoa.
/// </param>
public sealed record FaseNaVersaoVigente(
    ChaveLocal Chave,
    bool OrganizadaEmChamadas,
    Guid VersaoConfiguracaoId,
    IReadOnlyList<OfertaNaVersaoVigente> Ofertas,
    string? DadoDeElegibilidadeDoFada,
    bool AlgumDocumentoDependeDoVinculo);
