namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um pedido de documento já conferido e o documento que o mesmo pedido teria registrado antes.</summary>
internal static class PedidoDeTeste
{
    internal static readonly DateTimeOffset PedidoEm = new(2027, 1, 22, 14, 30, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset PrazoAte = PedidoEm.AddMinutes(60);

    private static readonly OcorrenciaDoItemDoEdital Item = OcorrenciaDoItemDoEdital.Criar(Guid.CreateVersion7(), "resultado-preliminar", 1);
    private static readonly OrigemDoDocumento Origem = new CalculoDeOrigem(Guid.CreateVersion7());

    internal static PedidoConferido Conferido(string resumo = "dados-do-pedido") => new(
        Item.ProcessoSeletivoId, Guid.CreateVersion7(), new UnidadeDaFase(Guid.CreateVersion7(), Guid.CreateVersion7()), Item, Origem, resumo);

    /// <summary>O documento em geração, pedido em <see cref="PedidoEm"/> com prazo de uma hora.</summary>
    internal static DocumentoDoResultado Documento(string resumo = "dados-do-pedido") => DocumentoDoResultado.Pedir(
        Item, Origem, Guid.CreateVersion7(), ResumoDoDocumento.ComAssinantes(resumo, OrigemDeTeste.Assinantes.Aptos),
        new("conta-ficticia", "Servidora de Teste", PedidoEm), PrazoAte, OrigemDeTeste.Assinantes);
}
