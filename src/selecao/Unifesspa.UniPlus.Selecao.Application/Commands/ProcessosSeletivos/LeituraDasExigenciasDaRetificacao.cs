namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê as exigências declaradas e as compara com as já publicadas.</summary>
public sealed class LeituraDasExigenciasDaRetificacao(LeituraDosCadastrosCitados cadastros,
    ExigenciasJaPublicadas identidades, ComparacaoComAVersaoBase comparacao)
{
    internal ComparacaoComAVersaoBase Comparacao => comparacao;

    internal async Task<Result<ExigenciasDaRetificacaoLidas>> LerAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, InstanteDoComando instante, CancellationToken cancellationToken,
        CadastrosCitadosNoDocumento? cadastrosJaLidos = null)
    {
        Result<CadastrosCitadosNoDocumento> lidos = cadastrosJaLidos is not null ? Result<CadastrosCitadosNoDocumento>.Success(cadastrosJaLidos)
            : await cadastros.LerAsync(CodigosCitadosNoDocumento.NasExigencias(documento.Declaracoes), instante, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<ExigenciasDaRetificacaoLidas>.Failure(lidos.Error!);
        Result<IReadOnlyDictionary<string, ExigenciaJaPublicada>> publicadas = await identidades.LerAsync(processo.Id, cancellationToken).ConfigureAwait(false);
        if (publicadas.IsFailure) return Result<ExigenciasDaRetificacaoLidas>.Failure(publicadas.Error!);
        AlteracoesDoDocumento alteracoes = documento.Alteracoes.ChavesDasExigencias(TipoDaAlteracao.ParteIncluida).Count > 0
            ? comparacao.CompararComAsJaPublicadas(versaoBase, documento.Enviado, publicadas.Value!, documento.Alteracoes) : documento.Alteracoes;
        ExigenciasLidas exigencias = ExigenciasDaRetificacao.Ler(documento.Declaracoes, lidos.Value!, configuracao,
            publicadas.Value!.ToDictionary(static item => item.Key, static item => item.Value.ExigenciaId, StringComparer.Ordinal));
        return Result<ExigenciasDaRetificacaoLidas>.Success(new(exigencias, alteracoes));
    }
}

internal sealed record ExigenciasDaRetificacaoLidas(ExigenciasLidas Exigencias, AlteracoesDoDocumento Alteracoes);
