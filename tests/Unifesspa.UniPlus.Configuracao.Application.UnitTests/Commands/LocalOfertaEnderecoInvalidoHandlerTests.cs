namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;
using Unifesspa.UniPlus.Configuracao.Application.Commands.LocaisOferta;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class LocalOfertaEnderecoInvalidoHandlerTests
{
    private static readonly EnderecoGeoInput EnderecoMalformado =
        new("123", new CidadeReferenciaInput("1504208", "Marabá", "PA"), NivelResolucaoEndereco.Logradouro, "logradouro");

    private static readonly EnderecoGeoInput EnderecoSemNada = new(null, null, null, null);

    private readonly ILocalOfertaRepository _repository = Substitute.For<ILocalOfertaRepository>();
    private readonly ICampusRepository _campusRepository = Substitute.For<ICampusRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact(DisplayName = "Criar com endereço malformado e tipo inválido acumula o tipo e depois o endereço")]
    public async Task Criar_EnderecoMalformadoETipoInvalido_AcumulaTipoDepoisEndereco()
    {
        var comando = new CriarLocalOfertaCommand(
            "INEXISTENTE", "1504208", "Marabá", "PA", null, EnderecoMalformado, null);

        Result<Guid> resultado = await CriarLocalOfertaCommandHandler.Handle(
            comando, _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.Errors.Select(erro => erro.Field).Should().Equal("tipo", "endereco.cep");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Criar com endereço malformado e demais campos válidos recusa só o endereço")]
    public async Task Criar_SoEnderecoMalformado_RecusaSoOEndereco()
    {
        var comando = new CriarLocalOfertaCommand(
            "POLO_DE_EDUCACAO_A_DISTANCIA", "1504208", "Marabá", "PA", null, EnderecoMalformado, null);

        Result<Guid> resultado = await CriarLocalOfertaCommandHandler.Handle(
            comando, _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.Errors.Select(erro => erro.Field).Should().Equal("endereco.cep");
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<LocalOferta>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Atualizar com endereço malformado e tipo inválido acumula o tipo e depois o endereço sem buscar o local")]
    public async Task Atualizar_EnderecoMalformadoETipoInvalido_AcumulaSemBuscarOLocal()
    {
        var comando = new AtualizarLocalOfertaCommand(
            Guid.CreateVersion7(), "INEXISTENTE", "1504208", "Marabá", "PA", null, EnderecoMalformado, null);

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            comando, _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.Errors.Select(erro => erro.Field).Should().Equal("tipo", "endereco.cep");
        await _repository.DidNotReceive().ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Criar com o endereço sem nenhum dado obrigatório recusa cada campo no seu caminho, depois do tipo")]
    public async Task Criar_EnderecoSemNada_RecusaCadaCampoNoSeuCaminho()
    {
        var comando = new CriarLocalOfertaCommand(
            "INEXISTENTE", "1504208", "Marabá", "PA", null, EnderecoSemNada, null);

        Result<Guid> resultado = await CriarLocalOfertaCommandHandler.Handle(
            comando, _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.Errors.Select(erro => erro.Field).Should().Equal(
            "tipo", "endereco.cep", "endereco.cidade.codigoIbge", "endereco.cidade.nome", "endereco.cidade.uf",
            "endereco.nivelResolucao", "endereco.origem");
    }
}
