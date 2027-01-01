namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class PreenchimentoDaConvocacaoRepository(
    UniPlusDbContext contexto, ValorGravadoDaResposta valores, IArquivosAApagarRepository arquivosAApagar,
    HistoricoDasRespostasNoEnvio historico, TimeProvider relogio) : IPreenchimentoDaConvocacaoRepository
{
    private readonly TraducaoDaInscricao _traducao = new(valores);

    public async Task<IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>> ListarSituacoesAsync(
        Guid inscricaoId, CancellationToken cancellationToken) =>
        await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null && p.Motivo == MotivoDoPreenchimento.Formulario)
            .Select(static p => new SituacaoDoPreenchimentoDaConvocacao(p.ConvocacaoId!.Value, p.FormularioCodigo!, p.Situacao, p.EnviadoEm))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>> ListarSituacoesDasConvocacoesAsync(
        IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken) =>
        await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.ConvocacaoId != null && convocacaoIds.Contains(p.ConvocacaoId.Value) && p.Motivo == MotivoDoPreenchimento.Formulario)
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

        return new GravacaoDoPreenchimentoDaConvocacao(contexto, _traducao, arquivosAApagar)
            .GravarAsync(preenchimento, relogio.GetUtcNow(), cancellationToken);
    }

    public async Task<Guid> GravarEnvioAsync(PreenchimentoDaConvocacao preenchimento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preenchimento);

        PreenchimentoGravadoDaConvocacao gravado = await new GravacaoDoPreenchimentoDaConvocacao(contexto, _traducao, arquivosAApagar)
            .GravarAsync(preenchimento, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        RegistroDoPreenchimentoDaConvocacao.MarcarEnviado(gravado.Registro, preenchimento);
        await historico.RegistrarAsync(
            preenchimento.Autoria, gravado.EnviadosAntes, gravado.EnviadosDepois(), cancellationToken).ConfigureAwait(false);
        return gravado.Registro.Id;
    }

    public async Task<Guid> ObterOuCriarAsync(
        Guid inscricaoId, ConvocacaoDoPreenchimento convocacao, string formularioCodigo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(convocacao);

        Guid? existente = await contexto.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId == convocacao.Id
                && p.FormularioCodigo == formularioCodigo && p.RecursoId == null)
            .Select(static p => (Guid?)p.Id)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return existente ?? Criar(inscricaoId, convocacao, formularioCodigo);
    }

    private Guid Criar(Guid inscricaoId, ConvocacaoDoPreenchimento convocacao, string formularioCodigo)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        PreenchimentoDoFormularioRecord novo = RegistroDoPreenchimentoDaConvocacao.Novo(inscricaoId, convocacao.Id, formularioCodigo, agora);
        RegistroDoPreenchimentoDaConvocacao.Registrar(contexto, novo, convocacao, agora);
        return novo.Id;
    }
}
