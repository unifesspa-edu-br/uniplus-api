namespace Unifesspa.UniPlus.Publicacoes.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Application.Commands.TiposAtoPublicado;
using Unifesspa.UniPlus.Publicacoes.Application.Persistence;
using Unifesspa.UniPlus.Publicacoes.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.Errors;
using Unifesspa.UniPlus.Publicacoes.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AtualizarTipoAtoPublicadoCommandHandlerTests
{
    private static readonly DateOnly Inicio = new(2026, 1, 1);

    private readonly ITipoAtoPublicadoRepository _repository = Substitute.For<ITipoAtoPublicadoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact(DisplayName = "Recusa quando o tipo de ato não existe")]
    public async Task Handle_NaoEncontrado_Falha()
    {
        _repository.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((TipoAtoPublicado?)null);

        Result resultado = await AtualizarTipoAtoPublicadoCommandHandler.Handle(
            Comando(Guid.NewGuid()), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.NaoEncontrado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    /// <remarks>A janela não mudou, logo nenhuma sobreposição pode ter surgido: a consulta seria um acesso ao banco inútil a cada atualização.</remarks>
    [Fact(DisplayName = "Não consulta sobreposição quando código e janela não mudam")]
    public async Task Handle_SoMudaNome_NaoConsultaSobreposicao()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();

        Result resultado = await AtualizarTipoAtoPublicadoCommandHandler.Handle(
            Comando(existente.Id) with { Nome = "Outro nome" }, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _repository.DidNotReceive().ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    public static TheoryData<DateOnly, DateOnly?> JanelasQueMudam => new()
    {
        { new DateOnly(2026, 3, 1), null },
        { new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1) },
    };

    /// <remarks>A própria versão é excluída da checagem: senão ela colidiria consigo mesma.</remarks>
    [Theory(DisplayName = "Consulta sobreposição quando a janela muda")]
    [MemberData(nameof(JanelasQueMudam))]
    public async Task Handle_MudaJanela_ConsultaSobreposicao(DateOnly inicio, DateOnly? fim)
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();
        ResponderSobreposicaoDeVigencia(false);
        AtualizarTipoAtoPublicadoCommand comando = Comando(existente.Id) with { VigenciaInicio = inicio, VigenciaFim = fim };

        await AtualizarTipoAtoPublicadoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        await _repository.Received(1).ExisteSobreposicaoDeVigenciaAsync(
            "EDITAL_ABERTURA", inicio, fim, existente.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código alterado sozinho é recusado no campo do código, sem consultar sobreposição — o código é a identidade do tipo")]
    public async Task Handle_ComCodigoAlterado_RecusaSemConsultarSobreposicao()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();

        Result resultado = await Atualizar(Comando(existente.Id) with { Codigo = "EDITAL_RETIFICACAO" });

        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.CodigoImutavel);
        ResumoDasRecusas.De(resultado.Errors).Should().Equal(("codigo", TipoAtoPublicadoErrorCodes.CodigoImutavel));
        await NaoConsultouSobreposicao();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Vigência sobreposta sozinha mantém o código e aponta o início da vigência")]
    public async Task Handle_ComSobreposicao_Falha()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();
        ResponderSobreposicaoDeVigencia(true);

        Result resultado = await Atualizar(Comando(existente.Id) with { VigenciaInicio = Inicio.AddMonths(2) });

        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.VigenciaSobreposta);
        ResumoDasRecusas.De(resultado.Errors).Should().Equal(("vigenciaInicio", TipoAtoPublicadoErrorCodes.VigenciaSobreposta));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código alterado e vigência sobreposta são recusados juntos, nesta ordem, com a consulta pelo código gravado")]
    public async Task Handle_ComCodigoAlteradoESobreposicao_SomaAsDuas()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();
        ResponderSobreposicaoDeVigencia(true);
        DateOnly novoInicio = Inicio.AddMonths(2);

        Result resultado = await Atualizar(
            Comando(existente.Id) with { Codigo = "EDITAL_RETIFICACAO", VigenciaInicio = novoInicio });

        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.CodigoImutavel);
        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("codigo", TipoAtoPublicadoErrorCodes.CodigoImutavel),
            ("vigenciaInicio", TipoAtoPublicadoErrorCodes.VigenciaSobreposta));
        await _repository.Received(1).ExisteSobreposicaoDeVigenciaAsync(
            "EDITAL_ABERTURA", novoInicio, null, existente.Id, Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome vazio, código alterado e vigência sobreposta são recusados juntos, nesta ordem")]
    public async Task Handle_ComNomeVazioCodigoAlteradoESobreposicao_SomaAsTres()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();
        ResponderSobreposicaoDeVigencia(true);

        Result resultado = await Atualizar(
            Comando(existente.Id) with { Nome = "", Codigo = "EDITAL_RETIFICACAO", VigenciaInicio = Inicio.AddMonths(2) });

        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.NomeObrigatorio);
        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio),
            ("codigo", TipoAtoPublicadoErrorCodes.CodigoImutavel),
            ("vigenciaInicio", TipoAtoPublicadoErrorCodes.VigenciaSobreposta));
    }

    [Fact(DisplayName = "Nome vazio e código alterado são recusados juntos, sem consultar sobreposição")]
    public async Task Handle_ComNomeVazioECodigoAlterado_SomaAsDuas()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();

        Result resultado = await Atualizar(Comando(existente.Id) with { Nome = "", Codigo = "EDITAL_RETIFICACAO" });

        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio),
            ("codigo", TipoAtoPublicadoErrorCodes.CodigoImutavel));
        await NaoConsultouSobreposicao();
    }

    [Fact(DisplayName = "Nome vazio com a mesma vigência é recusado sozinho, sem consultar sobreposição")]
    public async Task Handle_ComNomeVazioSemMudarAVigencia_RecusaSoONome()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();

        Result resultado = await Atualizar(Comando(existente.Id) with { Nome = "" });

        ResumoDasRecusas.De(resultado.Errors).Should().Equal(("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio));
        await NaoConsultouSobreposicao();
    }

    [Fact(DisplayName = "Vigência recusada, com fim igual ao início, não consulta sobreposição mesmo mudando")]
    public async Task Handle_ComVigenciaRecusada_NaoConsultaSobreposicao()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();
        DateOnly novoInicio = Inicio.AddMonths(2);

        Result resultado = await Atualizar(
            Comando(existente.Id) with { Nome = "", VigenciaInicio = novoInicio, VigenciaFim = novoInicio });

        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio),
            ("vigenciaFim", TipoAtoPublicadoErrorCodes.VigenciaFimAnteriorAoInicio));
        await NaoConsultouSobreposicao();
    }

    [Fact(DisplayName = "Declaração recusada e tipo inexistente somam as recusas e o aviso")]
    public async Task Handle_ComDeclaracaoRecusadaETipoInexistente_SomaAviso()
    {
        Guid id = Guid.NewGuid();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((TipoAtoPublicado?)null);

        Result resultado = await Atualizar(Comando(id) with { Codigo = "", Nome = "", VigenciaFim = Inicio });

        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("codigo", TipoAtoPublicadoErrorCodes.CodigoObrigatorio),
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio),
            ("vigenciaFim", TipoAtoPublicadoErrorCodes.VigenciaFimAnteriorAoInicio),
            (null, TipoAtoPublicadoErrorCodes.NaoEncontrado));
        await NaoConsultouSobreposicao();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código e nome omitidos são recusados como obrigatórios, sem conferir o código alterado")]
    public async Task Handle_ComCodigoENomeOmitidos_RecusaOsDois()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();

        Result resultado = await Atualizar(Comando(existente.Id) with { Codigo = null, Nome = null });

        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("codigo", TipoAtoPublicadoErrorCodes.CodigoObrigatorio),
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio));
    }

    [Fact(DisplayName = "Atributo ausente é recusado como obrigatório, acumulado com as demais recusas, sem mudar o tipo")]
    public async Task Handle_ComAtributoAusente_Acumula()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();

        Result resultado = await Atualizar(Comando(existente.Id) with { Nome = "E", ExigeAtoCorrigido = null });

        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("nome", TipoAtoPublicadoErrorCodes.NomeTamanho),
            ("exigeAtoCorrigido", CodigosDeValidacao.Obrigatorio));
        existente.Nome.Should().Be("Edital de abertura");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Início da vigência ausente é recusado e o tipo existente não muda")]
    public async Task Handle_ComInicioDaVigenciaAusente_NaoAlteraOTipo()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();

        Result resultado = await AtualizarTipoAtoPublicadoCommandHandler.Handle(
            Comando(existente.Id) with { VigenciaInicio = null }, _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Should().ContainSingle(e => e.Field == "vigenciaInicio" && e.Error.Code == CodigosDeValidacao.Obrigatorio);
        existente.VigenciaInicio.Should().Be(Inicio);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Violação da exclusion constraint de vigência descarta o rastreamento antes de devolver o conflito")]
    public async Task Handle_ColisaoNaExclusionConstraint_DescartaRastreamentoERetornaConflito()
    {
        TipoAtoPublicado existente = ExistenteNoRepositorio();
        ResponderSobreposicaoDeVigencia(false);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException(
                "conflito sintético de teste",
                new PostgresException("violação sintética de teste", "ERROR", "ERROR", "23P01", constraintName: RestricoesDoBanco.TipoDeAtoPublicadoCodigoVigencia)));

        Result resultado = await AtualizarTipoAtoPublicadoCommandHandler.Handle(
            Comando(existente.Id) with { VigenciaInicio = Inicio.AddMonths(2) },
            _repository, _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.VigenciaSobreposta);
        ResumoDasRecusas.De(resultado.Errors).Should().Equal(("vigenciaInicio", TipoAtoPublicadoErrorCodes.VigenciaSobreposta));
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private async Task<Result> Atualizar(AtualizarTipoAtoPublicadoCommand comando) =>
        await AtualizarTipoAtoPublicadoCommandHandler.Handle(comando, _repository, _unitOfWork, CancellationToken.None);

    private async Task NaoConsultouSobreposicao() =>
        await _repository.DidNotReceive().ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());

    private static TipoAtoPublicado Existente() =>
        new TipoAtoPublicadoDeTeste { CongelaConfiguracao = true, UnicoPorObjeto = true }.Criar().Value!;

    private TipoAtoPublicado ExistenteNoRepositorio()
    {
        TipoAtoPublicado existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        return existente;
    }

    private void ResponderSobreposicaoDeVigencia(bool existe) =>
        _repository.ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(existe);

    private static AtualizarTipoAtoPublicadoCommand Comando(Guid id) =>
        new(
            Id: id,
            Codigo: "EDITAL_ABERTURA",
            Nome: "Edital de abertura",
            CongelaConfiguracao: true,
            UnicoPorObjeto: true,
            EfeitoIrreversivel: false,
            EhResultado: false,
            PublicavelComoAvulso: false,
            ExigeAtoCorrigido: false,
            VigenciaInicio: Inicio);
}
