namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Abre para a banca um arquivo verificado que o recurso reenviou para ela, e nenhum outro. O que não existe, o de outro recurso, o que
/// não passou pela verificação e o que a pessoa não pode abrir têm a mesma recusa. A abertura é registrada antes do endereço.
/// </summary>
public sealed class AberturaDoArquivoDoReexame(
    LeituraDoReexame leitura, AcessoAoConteudoDoCadastro conteudo, EmissaoDoAcessoAoArquivo emissao)
{
    internal async Task<Result<AcessoArquivoDoCandidatoDto>> AbrirAsync(
        ObterAcessoAoArquivoDoReexameQuery query, CancellationToken cancellationToken)
    {
        Result<ReexameLido> lido = await leitura
            .LerAsync(new(query.ProcessoSeletivoId, query.AtoAutorizado, query.RecursoId), cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure)
        {
            return Result<AcessoArquivoDoCandidatoDto>.Failure(lido.Error!);
        }

        return QuePodeSerAberto(lido.Value!, query.ArquivoId) is { } achado
            ? await EmitirAsync(achado, lido.Value!.Leitor, query.Forma, cancellationToken).ConfigureAwait(false)
            : Result<AcessoArquivoDoCandidatoDto>.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
    }

    private static ArquivoDoReexame? QuePodeSerAberto(ReexameLido lido, Guid arquivoId)
    {
        foreach ((Guid item, DocumentoDoReexame documento) in lido.PorItem())
        {
            if (documento.Verificados.Any(arquivo => arquivo.Id == arquivoId))
            {
                return lido.ItensSemAcesso().Contains(item) ? null : ArquivoDoReexame.De(lido, documento, arquivoId);
            }
        }

        return null;
    }

    private async Task<Result<AcessoArquivoDoCandidatoDto>> EmitirAsync(
        ArquivoDoReexame achado, LeitorDosCadastros leitor, FormaDeEntregaDoArquivo forma, CancellationToken cancellationToken)
    {
        ArquivoDaApresentacao arquivo = achado.Arquivo;
        await conteudo.RegistrarAberturaDoArquivoAsync(leitor.Decisao, arquivo.Id, cancellationToken).ConfigureAwait(false);

        return await emissao.EmitirComONomeAsync(arquivo.ChaveDefinitiva!,
            $"{achado.Rotulo}.{FormatosDoArquivoDoCandidato.Extensao(arquivo.Formato)}", arquivo.TipoDeMidia, forma, cancellationToken)
            .ConfigureAwait(false);
    }
}
