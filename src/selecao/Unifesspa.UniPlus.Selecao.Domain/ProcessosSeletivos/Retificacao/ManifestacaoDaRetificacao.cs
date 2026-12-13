namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>Lê a manifestação de interesse enviada na retificação.</summary>
public static class ManifestacaoDaRetificacao
{
    public static ManifestacaoLida Ler(DeclaracoesDoDocumento declaracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        Result<ManifestacaoDeInteresse?> resultado = DeclaracaoDaManifestacaoDeInteresse.Declarar(declaracoes.ManifestacaoDeInteresse);
        return new(resultado.IsSuccess ? resultado.Value : null, OrigemNoDocumento.SoComPartesRecusadas(
            [.. resultado.Errors.Select(static causa => ParteRecusada.DoBloco(DeclaracaoDaManifestacaoDeInteresse.Campo, causa))]));
    }
}

/// <summary>A manifestação lida e as recusas de sua leitura.</summary>
public sealed record ManifestacaoLida(ManifestacaoDeInteresse? Valor, OrigemNoDocumento Origem);
