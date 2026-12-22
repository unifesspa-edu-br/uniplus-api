namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarConvocacoesDaInscricaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>> Handle(
        ListarConvocacoesDaInscricaoQuery query,
        AcessoAConvocacao acesso,
        IPreenchimentoDaConvocacaoRepository preenchimentos,
        IUserContext userContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(preenchimentos);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Result<ConvocacoesDaPessoa> daPessoa = await acesso
            .ListarAsync(query.ProcessoSeletivoId, userContext, "ler as convocações", cancellationToken).ConfigureAwait(false);
        if (daPessoa.IsFailure)
        {
            return Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Failure(daPessoa.Error!);
        }

        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(daPessoa.Value!.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Success(
            [.. daPessoa.Value.Convocacoes.Select(c => Resumo(c, situacoes, timeProvider.GetUtcNow()))]);
    }

    private static ConvocacaoDaInscricaoDto Resumo(
        ConvocacaoDaPessoa daPessoa, IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, DateTimeOffset agora) =>
        new(daPessoa.Convocacao.Id,
            daPessoa.Convocacao.NumeroDaChamada,
            daPessoa.Convocacao.FaseChave,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome,
            [.. daPessoa.Formularios.Select(f => Formulario(daPessoa.Convocacao.Id, f, situacoes, agora))]);

    private static FormularioDaConvocacaoResumoDto Formulario(
        Guid convocacaoId, FormularioDaChamada pedido, IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, DateTimeOffset agora)
    {
        string codigo = pedido.Formulario.Codigo.Valor;
        SituacaoDoPreenchimentoDaConvocacao[] doFormulario = [.. situacoes.Where(s => s.FormularioCodigo == codigo)];
        SituacaoDoPreenchimentoDaConvocacao? desta = doFormulario.SingleOrDefault(s => s.ConvocacaoId == convocacaoId);
        bool jaEnviado = doFormulario.Any(static s => s.Situacao == SituacaoDoPreenchimento.Enviado);
        return new(codigo, pedido.Formulario.Titulo, pedido.Prazo.Inicio, pedido.Prazo.Fim,
            desta is null ? null : CodigoComRotulo<SituacaoDoPreenchimento>.De(desta.Situacao),
            desta?.EnviadoEm, RascunhoDaConvocacao.Aceito(pedido.Prazo, jaEnviado, agora));
    }
}
