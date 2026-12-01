namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>Cifras e valores lidos durante a vida do repositório, pela identidade estável da resposta.</summary>
internal sealed class RespostasCifradasLidas
{
    private readonly Dictionary<(Guid Inscricao, string? Grupo, string? Membro, string Dado, int? Posicao), (JsonElement Valor, byte[] Cifra)> _lidas = [];

    public void Guardar(RespostaDaInscricaoRecord linha, (string Grupo, string Membro)? ocorrencia, JsonElement valor, byte[] cifra) =>
        _lidas[Chave(linha, ocorrencia)] = (valor.Clone(), cifra);

    public bool TentarReaproveitar(RespostaDaInscricaoRecord linha, (string Grupo, string Membro)? ocorrencia, JsonElement valor, out byte[]? cifra)
    {
        if (_lidas.TryGetValue(Chave(linha, ocorrencia), out (JsonElement Valor, byte[] Cifra) lida) && JsonElement.DeepEquals(valor, lida.Valor))
        {
            cifra = lida.Cifra;
            return true;
        }

        cifra = null;
        return false;
    }

    private static (Guid, string?, string?, string, int?) Chave(RespostaDaInscricaoRecord linha, (string Grupo, string Membro)? ocorrencia) =>
        (linha.InscricaoId, ocorrencia?.Grupo, ocorrencia?.Membro, linha.DadoCodigo, linha.Posicao);
}
