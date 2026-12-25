namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que quem vota ou assina o parecer leu do cadastro antes dos bloqueios.</summary>
/// <param name="Conteudo">Os documentos, os motivos e os itens de conferência.</param>
/// <param name="Envios">Os envios que a inscrição tinha quando os documentos foram lidos.</param>
internal sealed record DocumentosDaVotacao(ConteudoDoCadastro Conteudo, EnviosVistos Envios)
{
    internal IReadOnlyList<Guid> Comprovantes => Conteudo.Documentos.Lido.ComprovantesDaRevisao;

    internal Guid? EscolhaDaListaId => Conteudo.EscolhaDaListaId;

    internal bool EnviouNestaConvocacao => Conteudo.Documentos.EnviadoEm is not null;

    public override string ToString() => nameof(DocumentosDaVotacao);
}

/// <summary>Lê os documentos pela mesma leitura da consulta do cadastro, que dá o mesmo <c>ETag</c>, e confere se ela ainda vale.</summary>
public sealed class LeituraDosDocumentosEmVotacao(
    ConteudoLidoPelaBanca conteudos, EnviosDaInscricao envios, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<Result<DocumentosDaVotacao>> LerAsync(AvaliacaoEmVotacao lida, CancellationToken cancellationToken)
    {
        // Contados antes da leitura: um envio durante ela também aparece como mudança.
        EnviosVistos vistos = await envios.LerAsync(lida.Encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        Result<ConteudoDoCadastro> conteudo = await conteudos
            .LerAsync(lida.Avaliacao.Id, lida.Cadastro.NaVersao, lida.Leitor, cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<DocumentosDaVotacao>.ValidationFailure(conteudo.Errors)
            : Result<DocumentosDaVotacao>.Success(new(conteudo.Value!, vistos));
    }

    /// <summary>A recusa quando o cadastro já não está na versão que a pessoa leu; nula quando está.</summary>
    /// <param name="lidos">O que se leu antes dos bloqueios.</param>
    /// <param name="avaliacao">O cadastro carregado depois dos bloqueios.</param>
    /// <param name="precondicao">A versão do cadastro que a pessoa informou.</param>
    /// <param name="cancellationToken">Interrompe a conferência.</param>
    internal async Task<DomainError?> RecusaDaVersaoAsync(DocumentosDaVotacao lidos, AvaliacaoDaConvocacao avaliacao,
        PrecondicaoIfMatch precondicao, CancellationToken cancellationToken)
    {
        bool chegouOutro = await envios.ChegouOutroDepoisAsync(lidos.Envios, cancellationToken).ConfigureAwait(false);
        DocumentosRelidos relidos = new(lidos.Conteudo.Documentos.Analise, lidos.Comprovantes, lidos.EscolhaDaListaId,
            lidos.EnviouNestaConvocacao, EnvioDepoisDaLeitura: chegouOutro);
        return RevisaoRelida.Recusa(relidos, precondicao, avaliacoes.ObterVersaoDaLinha(avaliacao));
    }
}
