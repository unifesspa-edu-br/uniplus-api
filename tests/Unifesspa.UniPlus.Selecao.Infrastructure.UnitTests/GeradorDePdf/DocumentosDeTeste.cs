namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class DocumentosDeTeste
{
    public const string Titulo = "Resultado da classificação";
    public const string Secao = "Curso de Física";
    public const string Legenda = "Classificação do curso";
    public const string Motivo = "Documento ilegível";

    public static DocumentoComTabelas Resultado() => new(Titulo, [new SecaoDoDocumento(Secao, [Tabela()])]);

    public static DocumentoComTabelas ComOTextoEmTodosOsLugares(string texto) =>
        new(texto, [new SecaoDoDocumento(texto, [new TabelaDoDocumento(texto, [texto], [[texto]])])]);

    private static TabelaDoDocumento Tabela() => new(
        Legenda,
        ["Posição", "Nome", "Motivo"],
        [
            ["1", PersonasDeTeste.NomeSocialFernandaDrumond, "Não se aplica"],
            ["2", PersonasDeTeste.NomeKevinCarvalho, Motivo],
        ]);
}
