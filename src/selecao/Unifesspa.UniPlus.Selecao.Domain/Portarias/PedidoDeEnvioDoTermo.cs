namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Pedido de envio do arquivo de um termo: a portaria, o tamanho do arquivo, o prazo do envio e quem o pede.</summary>
public sealed record PedidoDeEnvioDoTermo(
    Guid ProcessoSeletivoId, Guid PortariaId, long TamanhoBytes, DateTimeOffset ExpiraEm, PessoaDaBanca Autora);
