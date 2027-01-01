namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Globalization;
using System.Net.Sockets;
using System.Text;

/// <summary>
/// Cliente HTTP na ponta da linha: envia bytes crus e lê a resposta, sem o HttpClient.
/// Finge o cliente que abandona o envio no meio do corpo e o que envia partes malformadas
/// sem sair da conexão. Um arquivo só, incluído nos projetos de unidade e de integração.
/// </summary>
internal sealed class ClienteDeHttpCru : IDisposable
{
    private readonly TcpClient _conexao;
    private readonly NetworkStream _fluxo;

    private ClienteDeHttpCru(TcpClient conexao)
    {
        _conexao = conexao;
        _fluxo = conexao.GetStream();
    }

    internal static async Task<ClienteDeHttpCru> ConectarAsync(Uri endereco)
    {
        TcpClient conexao = new();
        await conexao.ConnectAsync(endereco.Host, endereco.Port).ConfigureAwait(false);
        return new ClienteDeHttpCru(conexao);
    }

    internal async Task EnviarAsync(string texto)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(texto);
        await _fluxo.WriteAsync(bytes).ConfigureAwait(false);
        await _fluxo.FlushAsync().ConfigureAwait(false);
    }

    /// <summary>Lê até a linha em branco que encerra o bloco de cabeçalhos — o «100 Continue» ou os
    /// cabeçalhos da resposta. Devolve o bloco lido, sem o corpo.</summary>
    internal async Task<string> LerAteLinhaEmBrancoAsync(CancellationToken prazo)
    {
        StringBuilder recebido = new();
        byte[] um = new byte[1];
        while (!recebido.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            int lidos = await _fluxo.ReadAsync(um.AsMemory(), prazo).ConfigureAwait(false);
            if (lidos == 0)
            {
                break;
            }
            recebido.Append((char)um[0]);
        }
        return recebido.ToString();
    }

    /// <summary>Lê os cabeçalhos da resposta e o corpo que eles declaram — por tamanho fixo ou por
    /// partes. Sem nenhum dos dois, devolve só os cabeçalhos.</summary>
    internal async Task<string> LerRespostaAsync(CancellationToken prazo)
    {
        string cabecalhos = await LerAteLinhaEmBrancoAsync(prazo).ConfigureAwait(false);
        int? tamanho = TamanhoDoCorpo(cabecalhos);
        if (tamanho is > 0)
        {
            return cabecalhos + await LerCorpoAsync(tamanho.Value, prazo).ConfigureAwait(false);
        }
        return EhPartes(cabecalhos) ? cabecalhos + await LerPartesAsync(prazo).ConfigureAwait(false) : cabecalhos;
    }

    private async Task<string> LerCorpoAsync(int tamanho, CancellationToken prazo)
    {
        byte[] corpo = new byte[tamanho];
        int total = 0;
        while (total < corpo.Length)
        {
            int lidos = await _fluxo.ReadAsync(corpo.AsMemory(total), prazo).ConfigureAwait(false);
            if (lidos == 0)
            {
                break;
            }
            total += lidos;
        }
        return Encoding.UTF8.GetString(corpo, 0, total);
    }

    private async Task<string> LerPartesAsync(CancellationToken prazo)
    {
        StringBuilder corpo = new();
        while (true)
        {
            int tamanho = await LerTamanhoDaParteAsync(prazo).ConfigureAwait(false);
            if (tamanho == 0)
            {
                break;
            }
            byte[] parte = new byte[tamanho];
            await _fluxo.ReadExactlyAsync(parte.AsMemory(), prazo).ConfigureAwait(false);
            corpo.Append(Encoding.UTF8.GetString(parte));
            await LerLinhaAsync(prazo).ConfigureAwait(false);
        }
        return corpo.ToString();
    }

    private async Task<int> LerTamanhoDaParteAsync(CancellationToken prazo)
    {
        string linha = await LerLinhaAsync(prazo).ConfigureAwait(false);
        return Convert.ToInt32(linha.Trim(), 16);
    }

    private async Task<string> LerLinhaAsync(CancellationToken prazo)
    {
        StringBuilder linha = new();
        byte[] um = new byte[1];
        while (!linha.ToString().EndsWith("\r\n", StringComparison.Ordinal))
        {
            int lidos = await _fluxo.ReadAsync(um.AsMemory(), prazo).ConfigureAwait(false);
            if (lidos == 0)
            {
                break;
            }
            linha.Append((char)um[0]);
        }
        return linha.ToString();
    }

    private static bool EhPartes(string cabecalhos) =>
        cabecalhos.Contains("chunked", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fecha a conexão, como o cliente que fecha a aba no meio do envio.</summary>
    internal void Fechar() => _conexao.Close();

    private static int? TamanhoDoCorpo(string cabecalhos)
    {
        const string Prefixo = "Content-Length:";
        foreach (string linha in cabecalhos.Split('\n'))
        {
            if (linha.StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase))
            {
                string valor = linha[Prefixo.Length..].Trim();
                return int.TryParse(valor, CultureInfo.InvariantCulture, out int numero) ? numero : null;
            }
        }
        return null;
    }

    public void Dispose() => _conexao.Dispose();
}
