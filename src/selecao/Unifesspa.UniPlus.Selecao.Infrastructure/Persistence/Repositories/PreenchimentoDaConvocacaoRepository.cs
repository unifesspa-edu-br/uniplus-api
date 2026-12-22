namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class PreenchimentoDaConvocacaoRepository(
    UniPlusDbContext contexto, IUniPlusEncryptionService encryption, RespostasCifradasLidas cifrasLidas,
    IDocumentoDaInscricaoRepository documentos, TimeProvider relogio) : IPreenchimentoDaConvocacaoRepository
{
    private readonly TraducaoDaInscricao _traducao = new(new ValorGravadoDaResposta(encryption, cifrasLidas));

    public async Task<IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>> ListarSituacoesAsync(
        Guid inscricaoId, CancellationToken cancellationToken) =>
        await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null)
            .Select(static p => new SituacaoDoPreenchimentoDaConvocacao(p.ConvocacaoId!.Value, p.FormularioCodigo!, p.Situacao, p.EnviadoEm))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<PreenchimentoDoCandidato> ObterConteudoAsync(
        Guid inscricaoId, IReadOnlyCollection<string> formularioCodigos, Guid convocacaoId, CancellationToken cancellationToken)
    {
        InscricaoRecord inscricao = await contexto.Inscricoes.AsNoTracking()
            .SingleAsync(i => i.Id == inscricaoId, cancellationToken).ConfigureAwait(false);
        LinhasDaInscricao linhas = await LinhasDaConvocacao
            .LerAsync(contexto, inscricaoId, formularioCodigos, convocacaoId, cancellationToken).ConfigureAwait(false);
        FormularioDaInscricao conteudo = await _traducao.FormularioAsync(inscricao, linhas, cancellationToken).ConfigureAwait(false);
        return conteudo.Preenchimento;
    }

    public Task GravarRascunhoAsync(PreenchimentoDaConvocacao preenchimento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preenchimento);

        return new GravacaoDoRascunhoDaConvocacao(contexto, _traducao, documentos)
            .GravarAsync(preenchimento, relogio.GetUtcNow(), cancellationToken);
    }
}
