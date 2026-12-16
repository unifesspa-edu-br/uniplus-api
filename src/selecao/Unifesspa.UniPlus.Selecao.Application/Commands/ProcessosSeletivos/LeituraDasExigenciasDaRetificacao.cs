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
public sealed class LeituraDasExigenciasDaRetificacao(LeituraDosCadastrosCitados cadastros)
{
    internal async Task<Result<ExigenciasLidas>> LerAsync(DocumentoDaRetificacao documento, ConfiguracaoDeclarada configuracao,
        IReadOnlyDictionary<string, ExigenciaJaPublicada> publicadas, InstanteDoComando instante, CancellationToken cancellationToken,
        CadastrosCitadosNoDocumento? cadastrosJaLidos = null)
    {
        Result<CadastrosCitadosNoDocumento> lidos = cadastrosJaLidos is not null ? Result<CadastrosCitadosNoDocumento>.Success(cadastrosJaLidos)
            : await cadastros.LerAsync(CodigosCitadosNoDocumento.NasExigencias(documento.Declaracoes), instante, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<ExigenciasLidas>.Failure(lidos.Error!);
        ExigenciasLidas exigencias = ExigenciasDaRetificacao.Ler(documento.Declaracoes, lidos.Value!, configuracao,
            publicadas.ToDictionary(static item => item.Key, static item => item.Value.ExigenciaId, StringComparer.Ordinal));
        return Result<ExigenciasLidas>.Success(exigencias);
    }
}
