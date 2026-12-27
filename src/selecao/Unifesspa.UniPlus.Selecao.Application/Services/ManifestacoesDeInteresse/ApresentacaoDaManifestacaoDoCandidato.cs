namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// Monta o que o candidato vê: a situação de cada chamada e os comprovantes. O nome do curso é o da versão em que a inscrição foi enviada, e
/// não o da versão vigente.
/// </summary>
public sealed class ApresentacaoDaManifestacaoDoCandidato(IProcessoSeletivoRepository processos, ContextoDaVersaoFixadaResolver versoes)
{
    internal async Task<ManifestacaoDeInteresseDoCandidatoDto> SituacaoAsync(
        ManifestacaoDoCandidato manifestacao, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        CursoDaManifestacaoDto? curso = await CursoAsync(manifestacao.Inscricao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ComprovanteDaManifestacaoDto> comprovantes = await MontarAsync(
            manifestacao.Inscricao, manifestacao.Confirmacoes, curso, cancellationToken).ConfigureAwait(false);

        return new(
            manifestacao.SituacaoSemChamada is { } situacao ? CodigoComRotulo<SituacaoSemChamadaComPrazo>.De(situacao) : null,
            curso,
            [.. manifestacao.Prazos.Select(prazo => Chamada(prazo,
                comprovantes.FirstOrDefault(comprovante => comprovante.NumeroDaChamada == prazo.NumeroDaChamada.Valor),
                manifestacao.DeclaracoesPorPrazo[prazo.Id], manifestacao.PrazosImpedidosPelaConvocacao.Contains(prazo.Id), agora))]);
    }

    internal async Task<ComprovanteDaManifestacaoDto> ComprovanteAsync(
        Inscricao inscricao, ManifestacaoDeInteresseRecebida confirmacao, CancellationToken cancellationToken)
    {
        CursoDaManifestacaoDto? curso = await CursoAsync(inscricao, cancellationToken).ConfigureAwait(false);
        return (await MontarAsync(inscricao, [confirmacao], curso, cancellationToken).ConfigureAwait(false))[0];
    }

    private static ChamadaDaManifestacaoDoCandidatoDto Chamada(PrazoDaManifestacaoDeInteresse prazo,
        ComprovanteDaManifestacaoDto? comprovante, ManifestacaoDeInteresse declaracao, bool impedidaPelaConvocacao, DateTimeOffset agora)
    {
        SituacaoDaChamadaDoCandidato situacao = (comprovante, impedidaPelaConvocacao) switch
        {
            (not null, _) => SituacaoDaChamadaDoCandidato.Confirmada,
            (null, true) => SituacaoDaChamadaDoCandidato.JaConvocada,
            _ => SituacaoPeloPeriodo(prazo.Periodo.PosicaoDe(agora)),
        };
        return new(prazo.NumeroDaChamada.Valor, prazo.Inicio, prazo.Fim, CodigoComRotulo<SituacaoDaChamadaDoCandidato>.De(situacao),
            CodigoComRotulo<ManifestacaoDeInteresse>.De(declaracao), comprovante);
    }

    private static SituacaoDaChamadaDoCandidato SituacaoPeloPeriodo(PosicaoNaJanela posicao) => posicao switch
    {
        PosicaoNaJanela.Antes => SituacaoDaChamadaDoCandidato.AindaNaoAberto,
        PosicaoNaJanela.Depois => SituacaoDaChamadaDoCandidato.Encerrado,
        _ => SituacaoDaChamadaDoCandidato.Aberto,
    };

    private async Task<IReadOnlyList<ComprovanteDaManifestacaoDto>> MontarAsync(Inscricao inscricao,
        IReadOnlyList<ManifestacaoDeInteresseRecebida> confirmacoes, CursoDaManifestacaoDto? curso, CancellationToken cancellationToken)
    {
        if (confirmacoes.Count == 0)
        {
            return [];
        }

        string nome = await processos.ObterNomeAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false) ?? string.Empty;
        return [.. confirmacoes.Select(confirmacao => new ComprovanteDaManifestacaoDto(confirmacao.Id, inscricao.Estado.NumeroInscricao!,
            inscricao.ProcessoSeletivoId, nome, confirmacao.NumeroDaChamada.Valor, curso, confirmacao.ConfirmadaEm))];
    }

    private async Task<CursoDaManifestacaoDto?> CursoAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        (Guid ProcessoSeletivoId, Guid VersaoFormularioId) versao = (inscricao.ProcessoSeletivoId, inscricao.Formulario.VersaoFormularioId);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> ofertas =
            await versoes.OfertasDasVersoesAsync([versao], cancellationToken).ConfigureAwait(false);
        return CursoDaManifestacao.De(inscricao.Formulario.Preenchimento.Opcoes, ofertas.GetValueOrDefault(versao, []));
    }
}
