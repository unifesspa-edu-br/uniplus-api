namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Enums;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

/// <summary>As convocações de quem chama, cada formulário com o prazo de envio e o que já se enviou dele.</summary>
public sealed class ResumosDasConvocacoes(
    IPreenchimentoDaConvocacaoRepository preenchimentos, IComprovanteDaInscricaoRepository comprovantes,
    ICorrecaoPendenteRepository correcoes, DocumentosEnviadosDaInscricao enviados)
{
    public async Task<IReadOnlyList<ConvocacaoDaInscricaoDto>> LerAsync(
        ConvocacoesDaPessoa daPessoa, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(daPessoa);

        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(daPessoa.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ComprovantesDoFormularioNaConvocacao> emitidos = await comprovantes
            .ContarComprovantesDasConvocacoesAsync(daPessoa.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        List<ConvocacaoDaInscricaoDto> resumos = [];
        foreach (ConvocacaoDaPessoa convocacao in daPessoa.Convocacoes)
        {
            IReadOnlySet<string> alterados = await AlteradosAsync(daPessoa.Inscricao.Id, convocacao.Convocacao.Id, situacoes, cancellationToken).ConfigureAwait(false);
            resumos.Add(Resumo(convocacao, new EnviosNoResumo(situacoes, emitidos, alterados), agora));
        }

        return resumos;
    }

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

    private static ConvocacaoDaInscricaoDto Resumo(ConvocacaoDaPessoa daPessoa, EnviosNoResumo envios, DateTimeOffset agora) =>
        new(daPessoa.Convocacao.Id,
            daPessoa.Convocacao.NumeroDaChamada,
            daPessoa.Convocacao.FaseChave,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId,
            daPessoa.NomeDoCurso(),
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome,
            [.. daPessoa.Formularios.Select(f => ResumoDoFormularioDaConvocacao.De(daPessoa.Convocacao.Id, f, envios, agora))]);
}
