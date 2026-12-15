namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests;

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.API.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

public sealed class ListaDeConferenciaErrorMappingsTests
{
    [Fact]
    public void Mapeamentos_CodigosDeclarados_TodosEstaoMapeados()
    {
        using FileStream arquivo = File.OpenRead(typeof(ListaDeConferenciaErrorCodes).Assembly.Location);
        using PEReader assembly = new(arquivo);
        MetadataReader metadados = assembly.GetMetadataReader();
        TypeDefinition tipo = metadados.TypeDefinitions.Select(metadados.GetTypeDefinition)
            .Single(definicao => metadados.GetString(definicao.Name) == nameof(ListaDeConferenciaErrorCodes)
                && metadados.GetString(definicao.Namespace) == typeof(ListaDeConferenciaErrorCodes).Namespace);
        string[] codigos = [.. tipo.GetFields().Select(metadados.GetFieldDefinition)
            .Select(campo => metadados.GetConstant(campo.GetDefaultValue()))
            .Select(constante => metadados.GetBlobReader(constante.Value))
            .Select(blob => blob.ReadUTF16(blob.Length))];

        codigos.Should().NotBeEmpty();
        ListaDeConferenciaErrorMappings.Todos.Select(mapeamento => mapeamento.Key).Should().BeEquivalentTo(codigos);
    }

    [Fact]
    public void Mapeamento_ItemVazio_PublicaErroDeValidacao()
    {
        DomainErrorMapping mapeamento = ListaDeConferenciaErrorMappings.Todos.Single(item => item.Key == ListaDeConferenciaErrorCodes.ItemVazio).Value;
        mapeamento.Status.Should().Be(422);
        mapeamento.Code.Should().Be("uniplus.configuracao.lista_de_conferencia.item_vazio");
        mapeamento.Title.Should().Be("Item da lista de conferência vazio");
    }
}
