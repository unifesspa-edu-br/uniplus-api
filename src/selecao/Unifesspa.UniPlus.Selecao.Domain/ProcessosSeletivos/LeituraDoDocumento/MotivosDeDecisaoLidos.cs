namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os avisos que os motivos de decisão do documento merecem no salvamento do rascunho: a chave de fase ou de etapa que o documento
/// não declara, o motivo que o catálogo não conhece e o motivo repetido no mesmo lugar e tipo de decisão.
/// Nenhum deles recusa o rascunho; a publicação e a retificação os recusam. O motivo desativado não é aviso desta leitura: quem confere a escolha o recusa, como na tela. Cada aviso aponta o item pela posição que ele tinha na lista
/// enviada, a repetição aponta a segunda ocorrência, e nenhuma mensagem repete texto digitado.
/// </summary>
/// <param name="Avisos">Os avisos, na ordem das posições no documento e, dentro do item, a chave, o código e a repetição.</param>
public sealed record MotivosDeDecisaoLidos(IReadOnlyList<FieldError> Avisos)
{
    /// <summary>O ponteiro da coleção no documento.</summary>
    public const string Colecao = "/motivosDeDecisao";

    /// <summary>Confere os motivos declarados contra as fases e etapas do mesmo documento e contra os motivos que o catálogo tem, pelo tipo de decisão e pelo código.</summary>
    public static MotivosDeDecisaoLidos Ler(
        DeclaracoesDoDocumento declaracoes, IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> catalogo)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(catalogo);

        HashSet<string> fases = [.. declaracoes.Fases.Select(static fase => fase.Chave)];
        HashSet<string> etapas = [.. declaracoes.Etapas.Select(static etapa => etapa.Chave)];
        HashSet<(string?, string?, string, string)> escolhidos = [];

        return new(
        [
            .. declaracoes.MotivosDeDecisao
                .OrderBy(static motivo => motivo.PosicaoNoDocumento)
                .SelectMany(motivo => ChaveDoLugar(motivo, fases, etapas).Concat(NoCatalogo(motivo, catalogo)).Concat(Repeticao(motivo, escolhidos))),
        ]);
    }

    private static IEnumerable<FieldError> ChaveDoLugar(MotivoNoDocumento motivo, HashSet<string> fases, HashSet<string> etapas)
    {
        if (motivo.FaseChave is { } fase && !fases.Contains(fase))
        {
            yield return Aviso(motivo, "faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente, "A chave citada não é de nenhuma fase do cronograma deste documento.");
        }

        if (motivo.EtapaChave is { } etapa && !etapas.Contains(etapa))
        {
            yield return Aviso(motivo, "etapaChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente, "A chave citada não é de nenhuma etapa deste documento.");
        }
    }

    private static IEnumerable<FieldError> NoCatalogo(
        MotivoNoDocumento motivo, IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> catalogo)
    {
        if (motivo is { TipoDeDecisaoCodigo: { } tipo, Codigo: { } codigo } && !catalogo.ContainsKey((tipo, codigo)))
        {
            yield return Aviso(
                motivo,
                "codigo",
                MotivoDeDecisaoErrorCodes.NaoEncontrado,
                "O motivo não existe no catálogo para o tipo de decisão informado; troque-o antes de publicar.");
        }
    }

    // O lugar é a fase ou a etapa pela chave; o par de tipo e código completa a identidade, e a segunda ocorrência é a que se avisa.
    private static IEnumerable<FieldError> Repeticao(MotivoNoDocumento motivo, HashSet<(string?, string?, string, string)> escolhidos)
    {
        if (motivo is { TipoDeDecisaoCodigo: { } tipo, Codigo: { } codigo } && !escolhidos.Add((motivo.FaseChave, motivo.EtapaChave, tipo, codigo)))
        {
            yield return new FieldError(
                Item(motivo),
                new DomainError(MotivoDeDecisaoErrorCodes.JaEscolhido, "O motivo já foi escolhido neste mesmo lugar e tipo de decisão; a repetição não vale."));
        }
    }

    private static FieldError Aviso(MotivoNoDocumento motivo, string campo, string codigoDoErro, string mensagem) =>
        new($"{Item(motivo)}/{campo}", new DomainError(codigoDoErro, mensagem));

    private static string Item(MotivoNoDocumento motivo) =>
        string.Create(CultureInfo.InvariantCulture, $"{Colecao}/{motivo.PosicaoNoDocumento}");
}
