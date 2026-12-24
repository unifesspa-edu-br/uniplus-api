namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

/// <summary>A proteção dos campos da pessoa é declarada uma vez só, e vale igual na lista e no detalhe.</summary>
public sealed class PessoaNoCalculoDtoTests
{
    [Fact(DisplayName = "A lista e o detalhe têm a proteção que a base declara, e o detalhe não acrescenta campo protegido")]
    public void Pares_IguaisNaListaENoDetalhe()
    {
        ProtecaoDeclaradaNoDto.Pares<PessoaDoCalculoDto>().Should().BeEquivalentTo(ProtecaoDeclaradaNoDto.Pares<PessoaNoCalculoDto>());
        ProtecaoDeclaradaNoDto.Pares<DetalheDaPessoaDoCalculoDto>().Should().BeEquivalentTo(ProtecaoDeclaradaNoDto.Pares<PessoaNoCalculoDto>());
    }

    [Fact(DisplayName = "A representação em texto da linha da lista não mostra o nome")]
    public async Task ToString_SoOIdentificador()
    {
        CenarioDasPessoasDoCalculo cenario = new();
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true, sensiveis: true);

        (await cenario.ListarAsync(conta)).Value!.Itens[0].ToString().Should().Be($"PessoaDoCalculoDto {cenario.Ids[0]}");
    }
}
