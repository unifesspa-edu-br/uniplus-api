namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// A leitura única do nome de exibição e do CPF mascarado de várias inscrições, cada um à parte, para quem só pode ver um
/// deles não provocar a decifragem do outro. Não recebe a decisão de acesso: quem chama já a tomou.
/// </summary>
internal sealed class IdentificadoresDasInscricoes(
    UniPlusDbContext contexto, IUniPlusEncryptionService encryption, RespostasCifradasLidas cifrasLidas)
{
    private readonly NomeDeExibicaoDaInscricao _nomes = new(new ValorGravadoDaResposta(encryption, cifrasLidas));

    public Task<Dictionary<Guid, string>> LerNomesAsync(Guid[] inscricaoIds, CancellationToken cancellationToken) =>
        _nomes.LerAsync(contexto.RespostasDaInscricao, inscricaoIds, cancellationToken);

    public async Task<Dictionary<Guid, string>> LerCpfsMascaradosAsync(Guid[] inscricaoIds, CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> cpfs = await CpfDaInscricao
            .LerAsync(
                contexto.RespostasDaInscricao.Where(resposta => inscricaoIds.Contains(resposta.InscricaoId)), encryption,
                cancellationToken)
            .ConfigureAwait(false);

        return cpfs.ToDictionary(static cpf => cpf.Key, static cpf => Cpf.Mascarar(cpf.Value));
    }
}
