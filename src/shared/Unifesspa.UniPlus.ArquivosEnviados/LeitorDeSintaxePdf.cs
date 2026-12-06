namespace Unifesspa.UniPlus.ArquivosEnviados;

using System.Globalization;
using System.Text;

internal readonly record struct TokenPdf(string Tipo, string Valor);

internal sealed class LeitorDeSintaxePdf(byte[] dados)
{
    private const int LimiteDeProfundidade = 128;
    private const int LimiteDeToken = 1024 * 1024;
    private int _posicao;

    public TokenPdf? Proximo()
    {
        while (_posicao < dados.Length)
        {
            byte atual = dados[_posicao++];
            if (Espaco(atual)) { continue; }
            if (atual == '%') { PularComentario(); continue; }
            return LerToken(atual);
        }
        return null;
    }

    private TokenPdf LerToken(byte atual)
    {
        if (atual == '(') { PularString(); return new("valor", ""); }
        if (atual == '<') { return LerAbertura(); }
        if (atual == '>' && Consumir('>')) { return new(">>", ">>"); }
        if (atual is (byte)'[' or (byte)']') { string valor = ((char)atual).ToString(); return new(valor, valor); }
        if (atual == '/') { return new("nome", LerNome()); }
        if (Delimitador(atual)) { return new("valor", ""); }
        return LerPalavra();
    }

    private TokenPdf LerAbertura()
    {
        if (Consumir('<')) { return new("<<", "<<"); }
        int inicio = _posicao;
        while (_posicao < dados.Length && dados[_posicao] != '>') { AvancarLimitado(inicio); }
        if (_posicao < dados.Length) { _posicao++; }
        return new("valor", "");
    }

    private TokenPdf LerPalavra()
    {
        int inicio = _posicao - 1;
        while (_posicao < dados.Length && !Espaco(dados[_posicao]) && !Delimitador(dados[_posicao])) { AvancarLimitado(inicio); }
        return new("palavra", Encoding.Latin1.GetString(dados, inicio, _posicao - inicio));
    }

    private void PularComentario()
    {
        while (_posicao < dados.Length && dados[_posicao] is not (10 or 13)) { _posicao++; }
    }

    public (int Inicio, int Tamanho) PularFluxo(int? tamanho)
    {
        if (_posicao >= dados.Length || dados[_posicao] is not (10 or 13)) { throw new InvalidDataException(); }
        if (dados[_posicao++] == 13 && _posicao < dados.Length && dados[_posicao] == 10) { _posicao++; }
        int inicio = _posicao;
        int fim = LocalizarFimPeloTamanho(inicio, tamanho);
        if (fim >= 0) { return (inicio, fim - inicio); }
        int deslocamento = dados.AsSpan(inicio).IndexOf("endstream"u8);
        if (deslocamento < 0) { throw new InvalidDataException(); }
        fim = inicio + deslocamento;
        _posicao = fim + 9;
        return (inicio, fim - inicio);
    }

    private int LocalizarFimPeloTamanho(int inicio, int? tamanho)
    {
        if (tamanho is not >= 0 || tamanho > dados.Length - inicio) { return -1; }
        int candidato = inicio + tamanho.Value;
        int marcador = candidato;
        while (marcador < dados.Length && Espaco(dados[marcador])) { marcador++; }
        if (marcador <= inicio || !Espaco(dados[marcador - 1]) || !EhFim(marcador)) { return -1; }
        _posicao = marcador + 9;
        return candidato;
    }

    private bool EhFim(int posicao) => posicao <= dados.Length - 9 && dados.AsSpan(posicao, 9).SequenceEqual("endstream"u8)
        && (posicao + 9 == dados.Length || Espaco(dados[posicao + 9]) || Delimitador(dados[posicao + 9]));

    private string LerNome()
    {
        int inicio = _posicao;
        using MemoryStream nome = new();
        while (_posicao < dados.Length && !Espaco(dados[_posicao]) && !Delimitador(dados[_posicao]))
        {
            byte valor = dados[_posicao];
            if (valor == '#' && _posicao + 2 < dados.Length
                && byte.TryParse(Encoding.ASCII.GetString(dados, _posicao + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte decodificado))
            { valor = decodificado; _posicao += 2; }
            nome.WriteByte(valor);
            AvancarLimitado(inicio);
        }
        return Encoding.Latin1.GetString(nome.ToArray());
    }

    private void PularString()
    {
        int profundidade = 1;
        int inicio = _posicao;
        while (_posicao < dados.Length && profundidade > 0)
        {
            byte valor = dados[_posicao];
            AvancarLimitado(inicio);
            if (valor == '\\' && _posicao < dados.Length) { AvancarLimitado(inicio); }
            else if (valor == '(' && ++profundidade > LimiteDeProfundidade) { throw new InvalidDataException(); }
            else if (valor == ')') { profundidade--; }
        }
        if (profundidade != 0) { throw new InvalidDataException(); }
    }

    private void AvancarLimitado(int inicio)
    {
        if (++_posicao - inicio > LimiteDeToken) { throw new InvalidDataException(); }
    }
    private bool Consumir(char valor)
    {
        if (_posicao >= dados.Length || dados[_posicao] != valor) { return false; }
        _posicao++;
        return true;
    }
    private static bool Espaco(byte valor) => valor is 0 or 9 or 10 or 12 or 13 or 32;
    private static bool Delimitador(byte valor) => valor is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']' or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'%';
}
