namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class DocumentosDeTeste
{
    public const string Titulo = "Resultado da classificação";
    public const string Secao = "Curso de Física";
    public const string Legenda = "Classificação do curso";
    public const string Motivo = "Documento ilegível";

    public const string LocalEData = "Marabá/PA, 28 de janeiro de 2027";
    public const string PrimeiraAssinante = "Betina Fictícia dos Santos";
    public const string SegundoAssinante = "Breno Fictício de Souza";

    public static AssinantesDoDocumento Assinantes { get; } = new(LocalEData, [PrimeiraAssinante, SegundoAssinante]);

    public static DocumentoComTabelas Resultado(OrientacaoDaPagina orientacao = OrientacaoDaPagina.EmPe) =>
        ComAssinantes(Assinantes, orientacao);

    public static DocumentoComTabelas ComAssinantes(AssinantesDoDocumento assinantes, OrientacaoDaPagina orientacao = OrientacaoDaPagina.EmPe) =>
        new(Titulo, orientacao, [new SecaoDoDocumento(Secao, [Tabela()])], assinantes);

    public static DocumentoComTabelas ComOTextoEmTodosOsLugares(string texto) =>
        new(texto, OrientacaoDaPagina.EmPe, [new SecaoDoDocumento(texto, [new TabelaDoDocumento(texto, [texto], [[texto]])])],
            new AssinantesDoDocumento(texto, [texto]));

    private static TabelaDoDocumento Tabela() => new(
        Legenda,
        ["Posição", "Nome", "Motivo"],
        [
            ["1", PersonasDeTeste.NomeSocialFernandaDrumond, "Não se aplica"],
            ["2", PersonasDeTeste.NomeKevinCarvalho, Motivo],
        ]);
}
