namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.CatalogoDeProtecaoDeTeste;

/// <summary>
/// O item da solicitação sem identificador não vence a recusa de permissão do cadastro pedido (ADR-0078) e não impede a
/// busca dos outros itens: as recusas dos itens saem juntas.
/// </summary>
public sealed class ItemAusenteNaSolicitacaoDaProtecaoTests
{
    private readonly ITipoDocumentoRepository _tipos = Substitute.For<ITipoDocumentoRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly RegistroDeEmailsDeTeste _registro = new();

    private Task<(Result<SolicitacaoDaProtecaoDto> Resposta, IEnumerable<object> Mensagens)> EnviarAsync(
        IVerificadorDeAcesso verificador, params ItemParaSolicitarDto?[] itens)
    {
        ITitularesDaPermissao titulares = Substitute.For<ITitularesDaPermissao>();
        titulares.ListarEmailsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(["caroline.bastos@unifesspa.edu.br"]);

        return SolicitarAprovacaoDaProtecaoCommandHandler.Handle(
            new SolicitarAprovacaoDaProtecaoCommand(itens),
            new SolicitacaoDaProtecaoDoCatalogo(
                _tipos, _dados, Substitute.For<IAtoDaProtecaoDoCatalogoRepository>(), _unitOfWork, titulares, Relogio()),
            verificador,
            UsuarioIsabella(),
            _registro,
            CancellationToken.None);
    }

    [Fact(DisplayName = "O dado sem identificador de quem só mantém tipos de documento é recusado por falta de permissão, não por ausência")]
    public async Task Handle_DadoSemIdentificadorSemPermissaoDeDados_RecusaPorPermissao()
    {
        (Result<SolicitacaoDaProtecaoDto> resposta, _) = await EnviarAsync(
            VerificadorCom(PermissaoConfiguracao.TiposDocumentoManter), new ItemParaSolicitarDto("DADO_DO_CANDIDATO", null));

        resposta.Error!.Code.Should().Be(ProtecaoDoCatalogoErrorCodes.SemPermissaoNoCatalogo);
        resposta.Errors.Should().NotContain(static e => e.Error.Code == CodigosDeValidacao.Obrigatorio);
        await _tipos.DidNotReceiveWithAnyArgs().ListarPendentesPorIdAsync(default!, default);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O item sem identificador e o item informado que não está pendente saem juntos, cada um na sua posição")]
    public async Task Handle_ItemSemIdentificadorEOutroNaoPendente_RecusaOsDois()
    {
        _tipos.ListarPendentesPorIdAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<TipoDocumento>)[]);

        (Result<SolicitacaoDaProtecaoDto> resposta, _) = await EnviarAsync(
            VerificadorCom(PermissaoConfiguracao.TiposDocumentoManter),
            new ItemParaSolicitarDto("TIPO_DOCUMENTO", null), new ItemParaSolicitarDto("TIPO_DOCUMENTO", Guid.NewGuid()));

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].id", CodigosDeValidacao.Obrigatorio),
            ("itens[1].id", ProtecaoDoCatalogoErrorCodes.ItemNaoPendente));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
