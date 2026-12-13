namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As modalidades da convocação que o documento declara numa banca, copiadas do cadastro que a leitura já trouxe. Sem a
/// declaração, o valor é nulo e a banca atende o público inteiro; as recusas de código desconhecido e de código repetido ficam
/// na parte da banca.
/// </summary>
internal static class LeituraDasModalidadesDaBanca
{
    internal static ValorLido<IReadOnlyList<ModalidadeDaConvocacaoCopiada>?> Ler(
        BancaNoDocumento banca, CadastrosCitadosNoDocumento cadastros, string lista, string citacao)
    {
        if (banca.ModalidadesDaConvocacao is null)
        {
            return new(null, []);
        }

        string campo = $"{lista}[{banca.PosicaoNoDocumento}]";
        Kernel.Results.Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>> resolvidas =
            ModalidadesDaBanca.Resolver(banca.ModalidadesDaConvocacao, cadastros.ModalidadeDaConvocacao, campo, citacao);

        return new(
            resolvidas.Value,
            [.. resolvidas.Errors.Select(erro => new RecusaDaParte(lista, erro.Field!, banca.PosicaoNoDocumento, banca.Chave, erro.Error))]);
    }
}
