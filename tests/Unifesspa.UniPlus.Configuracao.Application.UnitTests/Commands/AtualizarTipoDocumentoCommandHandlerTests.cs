namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class AtualizarTipoDocumentoCommandHandlerTests
{
    private readonly ITipoDocumentoRepository _repository = Substitute.For<ITipoDocumentoRepository>();
    private readonly ICategoriaDocumentoRepository _categoriaRepository = Substitute.For<ICategoriaDocumentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly GravacaoDoTipoDocumento _gravacao;

    public AtualizarTipoDocumentoCommandHandlerTests()
    {
        _gravacao = new GravacaoDoTipoDocumento(_repository, _categoriaRepository, _unitOfWork);

        // O caso comum é a categoria existir; o teste que exercita a ausência
        // sobrescreve esta configuração.
        _categoriaRepository.CodigoExisteEntreVivosAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(true);
    }

    private static TipoDocumento TipoExistente(string codigo = "CIN", string categoria = "IDENTIFICACAO") =>
        TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(codigo, "Carteira de Identidade Nacional", null, categoria, null, null, null, ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.", HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private static AtualizarTipoDocumentoCommand Comando(Guid id, string codigo = "CIN", string categoria = "IDENTIFICACAO") =>
        new(id, codigo, "Carteira de Identidade Nacional", categoria, "Documento unificado", "pdf", 5, null,
            "PESSOAL", "Comprovação documental do candidato.", "CUMPRIMENTO_OBRIGACAO_LEGAL");

    [Fact(DisplayName = "Tipo inexistente retorna NaoEncontrado (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((TipoDocumento?)null);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(Comando(id), _gravacao, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.NaoEncontrado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A corrida no índice único do código devolve CodigoJaExiste e descarta o rastreamento, para o save automático não estourar fora do catch")]
    public async Task Handle_CorridaNoIndiceUnico_TraduzEDescartaRastreamento()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException(
                "violação sintética de teste",
                new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: RestricoesDoBanco.TipoDeDocumentoCodigoAtivos)));

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id), _gravacao, CancellationToken.None);

        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CodigoJaExiste);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Handle_CorridaNoIndiceUnico_ApontaCodigo()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException(
                "violação sintética de teste",
                new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: RestricoesDoBanco.TipoDeDocumentoCodigoAtivos)));

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id), _gravacao, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("codigo", TipoDocumentoErrorCodes.CodigoJaExiste));
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Trocar para categoria ausente do cadastro é recusado sem persistir")]
    public async Task Handle_NovaCategoriaInexistente_Recusa()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _categoriaRepository.CodigoExisteEntreVivosAsync("INEXISTENTE", null, Arg.Any<CancellationToken>())
            .Returns(false);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id, categoria: "INEXISTENTE"), _gravacao, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CategoriaNaoEncontrada);
        resultado.Errors[0].Field.Should().Be("categoria");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// A categoria pode ser removida ou renomeada sem tocar nos tipos que a referenciavam. Exigir categoria viva
    /// a cada edição travaria a manutenção desses tipos — nem corrigir o nome deles seria possível.
    /// </summary>
    [Fact(DisplayName = "Tipo cuja categoria saiu do cadastro continua editável nos demais campos")]
    public async Task Handle_CategoriaOrfaInalterada_NaoConsultaOCadastroEAtualiza()
    {
        TipoDocumento existente = TipoExistente("CIN", categoria: "CATEGORIA_REMOVIDA");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _categoriaRepository.CodigoExisteEntreVivosAsync("CATEGORIA_REMOVIDA", null, Arg.Any<CancellationToken>())
            .Returns(false);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id, categoria: "CATEGORIA_REMOVIDA"), _gravacao, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _categoriaRepository.DidNotReceive()
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um código que colide com outro tipo vivo retorna conflito (409)")]
    public async Task Handle_CodigoColidente_RetornaConflito()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        // O novo código "RG" já pertence a outro tipo vivo.
        _repository.CodigoExisteEntreVivosAsync(Codigo("RG"), existente.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id, codigo: "RG"), _gravacao, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CodigoJaExiste);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um código distinto e livre é aceito e persiste")]
    public async Task Handle_CodigoDistintoLivre_Aceita()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CodigoExisteEntreVivosAsync(Codigo("CIN_NOVO"), existente.Id, Arg.Any<CancellationToken>()).Returns(false);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id, codigo: "CIN_NOVO"), _gravacao, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        existente.Codigo.Valor.Should().Be("CIN_NOVO");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome vazio e tipo inexistente são recusados juntos")]
    public async Task Handle_IdInexistenteComNomeVazio_AcumulaRecusas()
    {
        AtualizarTipoDocumentoCommand comando = Comando(Guid.CreateVersion7()) with { Nome = "" };

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(comando, _gravacao, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.NomeObrigatorio);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", TipoDocumentoErrorCodes.NomeObrigatorio), (null, TipoDocumentoErrorCodes.NaoEncontrado));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código colidente e nome vazio são recusados juntos")]
    public async Task Handle_CodigoColidenteComNomeVazio_AcumulaRecusas()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CodigoExisteEntreVivosAsync(Arg.Any<CodigoTipoDocumento>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(true);

        AtualizarTipoDocumentoCommand comando = Comando(existente.Id, codigo: "RG") with { Nome = "" };

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(comando, _gravacao, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.NomeObrigatorio);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", TipoDocumentoErrorCodes.NomeObrigatorio), ("codigo", TipoDocumentoErrorCodes.CodigoJaExiste));
        await _repository.Received(1)
            .CodigoExisteEntreVivosAsync(Arg.Any<CodigoTipoDocumento>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar com código aceito consulta a unicidade excluindo o próprio tipo")]
    public async Task Handle_CodigoInalterado_ConsultaUnicidadeExcluindoOTipo()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id, codigo: "CIN"), _gravacao, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _repository.Received(1)
            .CodigoExisteEntreVivosAsync(Codigo("CIN"), existente.Id, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O conflito de concorrência na gravação devolve o conflito e descarta o rastreamento")]
    public async Task Handle_ConflitoDeConcorrencia_DevolveConflitoEDescarta()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException("conflito sintético de teste"));

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(Comando(existente.Id), _gravacao, CancellationToken.None);

        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.ConflitoDeConcorrencia);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Categoria inexistente e código colidente são recusados juntos")]
    public async Task Handle_CategoriaInexistenteECodigoColidente_AcumulaRecusas()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _categoriaRepository.CodigoExisteEntreVivosAsync("INEXISTENTE", null, Arg.Any<CancellationToken>()).Returns(false);
        _repository.CodigoExisteEntreVivosAsync(Codigo("RG"), existente.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id, codigo: "RG", categoria: "INEXISTENTE"), _gravacao, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("categoria", TipoDocumentoErrorCodes.CategoriaNaoEncontrada), ("codigo", TipoDocumentoErrorCodes.CodigoJaExiste));
        await _repository.Received(1).CodigoExisteEntreVivosAsync(Codigo("RG"), existente.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A edição recusada pelo agregado não grava nem altera o tipo")]
    public async Task Handle_CodigoLivreComNomeMuitoCurto_NaoGravaENaoAltera()
    {
        TipoDocumento existente = TipoExistente("CIN");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(
            Comando(existente.Id) with { Nome = "A" }, _gravacao, CancellationToken.None);

        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.NomeTamanho);
        existente.Nome.Should().Be("Carteira de Identidade Nacional");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    /// Constrói o value object do código para casar com a assinatura do repositório,
    /// que recebe `CodigoTipoDocumento` — não a string crua.
    private static CodigoTipoDocumento Codigo(string valor) => CodigoTipoDocumento.Criar(valor).Value!;


    [Fact]
    public async Task Handle_CamposInvalidosETipoInexistente_RetornaTodasAsRecusas()
    {
        AtualizarTipoDocumentoCommand comando = ComandoComCamposInvalidos();
        Result resultado = await AtualizarTipoDocumentoCommandHandler.Handle(comando, _gravacao, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoDocumentoErrorCodes.CodigoObrigatorio), ("nome", TipoDocumentoErrorCodes.NomeObrigatorio),
            ("descricao", TipoDocumentoErrorCodes.DescricaoTamanho), ("categoria", TipoDocumentoErrorCodes.CategoriaObrigatoria),
            ("formatosAceitos", TipoDocumentoErrorCodes.FormatosAceitosTamanho), ("tamanhoMaximoMb", TipoDocumentoErrorCodes.TamanhoMaximoInvalido),
            ("tipoEquivalente", TipoDocumentoErrorCodes.TipoEquivalenteTamanho), ("classificacaoProtecao", TipoDocumentoErrorCodes.ProtecaoObrigatoria),
            ("finalidadeTratamento", TipoDocumentoErrorCodes.ProtecaoObrigatoria), ("hipoteseLegal", TipoDocumentoErrorCodes.ProtecaoObrigatoria),
            (null, TipoDocumentoErrorCodes.NaoEncontrado));
    }

    private static AtualizarTipoDocumentoCommand ComandoComCamposInvalidos() => Comando(Guid.CreateVersion7()) with
    {
        Codigo = "",
        Nome = "",
        Descricao = new string('a', 1001),
        Categoria = "",
        FormatosAceitos = new string('a', 201),
        TamanhoMaximoMb = 0,
        TipoEquivalente = new string('a', 51),
        ClassificacaoProtecao = null,
        FinalidadeTratamento = null,
        HipoteseLegal = null,
    };

}
