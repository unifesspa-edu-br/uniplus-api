namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Enums;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

/// <summary>As convocações de quem chama, cada formulário com o prazo de envio e o que já se enviou dele.</summary>
public sealed class ResumosDasConvocacoes(
    IPreenchimentoDaConvocacaoRepository preenchimentos, IComprovanteDaInscricaoRepository comprovantes,
    ICorrecaoPendenteRepository correcoes, DocumentosEnviadosDaInscricao enviados, PedidosEntreguesDaConvocacao entregues)
{
    public async Task<IReadOnlyList<ConvocacaoDaInscricaoDto>> LerAsync(
        ConvocacoesDaPessoa daPessoa, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(daPessoa);
        ArgumentNullException.ThrowIfNull(envio);

        EnviosNoResumo daInscricao = await EnviosAsync(daPessoa.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        List<ConvocacaoDaInscricaoDto> resumos = [];
        foreach (ConvocacaoDaPessoa convocacao in daPessoa.Convocacoes)
        {
            resumos.Add(await ResumirAsync((daPessoa.Inscricao.Id, convocacao), daInscricao, envio, cancellationToken).ConfigureAwait(false));
        }

        return resumos;
    }

    private async Task<ConvocacaoDaInscricaoDto> ResumirAsync((Guid InscricaoId, ConvocacaoDaPessoa Convocacao) alvo,
        EnviosNoResumo daInscricao, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        IReadOnlySet<string> alterados = await AlteradosAsync(
            alvo.InscricaoId, alvo.Convocacao.Convocacao.Id, daInscricao.Situacoes, cancellationToken).ConfigureAwait(false);
        EntregaDaPreAnalise entrega = await entregues
            .LerAsync(alvo.InscricaoId, alvo.Convocacao, envio.Instante, cancellationToken).ConfigureAwait(false);
        EnviosNoResumo daConvocacao = daInscricao with { FormulariosComArquivoAlterado = alterados, Pedidos = entrega.PorFormulario() };
        return Resumo(alvo.Convocacao, daConvocacao, envio, entrega.TemParecerPreliminar);
    }

    private async Task<EnviosNoResumo> EnviosAsync(Guid inscricaoId, CancellationToken cancellationToken) => new(
        await preenchimentos.ListarSituacoesAsync(inscricaoId, cancellationToken).ConfigureAwait(false),
        await comprovantes.ContarComprovantesDasConvocacoesAsync(inscricaoId, cancellationToken).ConfigureAwait(false),
        new HashSet<string>(StringComparer.Ordinal));

    private static bool EnviouNela(IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, Guid convocacaoId) =>
        situacoes.Any(s => s.ConvocacaoId == convocacaoId && s.Situacao == SituacaoDoPreenchimento.Enviado);

    // Só há correção pendente onde a convocação já enviou: as demais não custam consulta.
    private async Task<IReadOnlySet<string>> AlteradosAsync(
        Guid inscricaoId, Guid convocacaoId, IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, CancellationToken cancellationToken)
    {
        if (!EnviouNela(situacoes, convocacaoId))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        CorrecoesDaInscricao daConvocacao = await correcoes
            .ObterDaConvocacaoAsync(inscricaoId, convocacaoId, cancellationToken).ConfigureAwait(false);
        return await enviados.FormulariosComArquivoAlteradoAsync(inscricaoId, daConvocacao, cancellationToken).ConfigureAwait(false);
    }

    private static ConvocacaoDaInscricaoDto Resumo(
        ConvocacaoDaPessoa daPessoa, EnviosNoResumo envios, EnvioDasRespostas envio, bool temParecerPreliminar) =>
        new(daPessoa.Convocacao.Id,
            daPessoa.Convocacao.NumeroDaChamada,
            daPessoa.Convocacao.FaseChave,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId,
            daPessoa.NomeDoCurso(),
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome,
            [.. daPessoa.Formularios.Select(f => ResumoDoFormularioDaConvocacao.De(daPessoa.Convocacao.Id, f, envios, envio))],
            temParecerPreliminar);
}
