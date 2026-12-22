namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class EnviosDeFormulario(UniPlusDbContext contexto) : IEnviosDeFormulario
{
    public async Task<IReadOnlyList<EnvioDeFormulario>> PorInscricaoAsync(Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken = default) =>
        await ProjetarEnvios(DoProcesso(processoSeletivoId).Where(p => p.InscricaoId == inscricaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> ExisteNoProcessoAsync(Guid processoSeletivoId, string formularioCodigo, CancellationToken cancellationToken = default) =>
        // Conta também o envio de convocação: o formulário já respondido não sai do processo numa retificação.
        DoProcesso(processoSeletivoId).AnyAsync(p => p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null
            && p.Situacao == SituacaoDoPreenchimento.Enviado && p.FormularioCodigo == formularioCodigo, cancellationToken);

    private IQueryable<PreenchimentoDoFormularioRecord> DoProcesso(Guid processoSeletivoId)
    {
        IQueryable<InscricaoRecord> inscricoes = contexto.Inscricoes;
        return contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => inscricoes.Any(i => i.Id == p.InscricaoId && i.ProcessoSeletivoId == processoSeletivoId));
    }

    internal static IQueryable<EnvioDeFormulario> ProjetarEnvios(IQueryable<PreenchimentoDoFormularioRecord> preenchimentos) =>
        Enviados(preenchimentos).Select(p => new EnvioDeFormulario(p.FormularioCodigo!, p.FaseChave, p.VersaoConfiguracaoId, p.EnviadoEm!.Value));

    internal static IQueryable<PreenchimentoDoFormularioRecord> Enviados(IQueryable<PreenchimentoDoFormularioRecord> preenchimentos) =>
        preenchimentos.DaInscricao().Where(static p => p.Situacao == SituacaoDoPreenchimento.Enviado);
}
