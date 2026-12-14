namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Ler a inscrição (<c>GET .../inscricao</c>): devolve a do dono do token, pelo CPF do
/// claim, e confere o <c>contaId</c> gravado — nunca por id na rota.
/// </summary>
public sealed class ObterInscricaoQueryHandlerTests
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();

    private static IUserContext UsuarioComCpf(Cpf cpf, string contaId = "conta-1")
    {
        IUserContext contexto = Substitute.For<IUserContext>();
        contexto.Cpf.Returns(cpf.Valor);
        contexto.UserId.Returns(contaId);
        return contexto;
    }

    [Fact(DisplayName = "Sem o claim cpf no token, recusa sem consultar repositório nenhum")]
    public async Task Handle_SemCpfNoToken_Recusa()
    {
        IUserContext userContext = Substitute.For<IUserContext>();
        userContext.Cpf.Returns((string?)null);
        IConsultasDaInscricaoDoDono inscricaoRepository = Substitute.For<IConsultasDaInscricaoDoDono>();

        Result<InscricaoDto> resultado = await new FluxoDaInscricaoDeTeste
        {
            Consultas = inscricaoRepository,
            Usuario = userContext,
        }.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("Inscricao.CpfAusenteNoToken");
        await inscricaoRepository.DidNotReceive().ObterDonoDaAtivaPorProcessoECpfAsync(Arg.Any<Guid>(), Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem inscrição para o CPF e o processo, recusa como não encontrada, sem citar o CPF nem o processo")]
    public async Task Handle_SemInscricao_RecusaComoNaoEncontrada()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        IConsultasDaInscricaoDoDono inscricaoRepository = Substitute.For<IConsultasDaInscricaoDoDono>();
        inscricaoRepository.ObterDonoDaAtivaPorProcessoECpfAsync(ProcessoId, cpf, Arg.Any<CancellationToken>()).Returns((DonoDaInscricao?)null);

        Result<InscricaoDto> resultado = await new FluxoDaInscricaoDeTeste
        {
            Consultas = inscricaoRepository,
            Usuario = UsuarioComCpf(cpf),
        }.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("Inscricao.NaoEncontrada");
        resultado.Error.Message.Should().NotContain(cpf.Valor).And.NotContain(ProcessoId.ToString());
    }

    [Fact(DisplayName = "ContaId diferente do gravado para o mesmo CPF é recusado como dono divergente")]
    public async Task Handle_ContaIdDivergente_RecusaComoDonoDivergente()
    {
        Cpf cpf = PersonasDeTeste.KevinCarvalho;
        Inscricao existente = Inscricao.Iniciar(
            ProcessoId, cpf, "conta-original", "https://issuer", Guid.CreateVersion7(), RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;

        IConsultasDaInscricaoDoDono inscricaoRepository = Substitute.For<IConsultasDaInscricaoDoDono>();
        inscricaoRepository.ConfigurarLeituraDoDono(existente);

        FluxoDaInscricaoDeTeste fluxo = new() { Consultas = inscricaoRepository, Usuario = UsuarioComCpf(cpf, contaId: "conta-outro") };
        Result<InscricaoDto> resultado = await fluxo.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);
        await fluxo.Envios.DidNotReceiveWithAnyArgs().PorInscricaoAsync(default, default, default);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("Inscricao.DonoDivergente");
    }

    [Fact(DisplayName = "Inscrição do dono é devolvida com o ETag corrente e a avaliação da versão que ela fixou")]
    public async Task Handle_InscricaoDoDono_Devolve()
    {
        (Inscricao existente, FluxoDaInscricaoDeTeste fluxo) = MontarLeitura();
        Result<InscricaoDto> resultado = await fluxo.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Id.Should().Be(existente.Id);
        resultado.Value!.ETag.Should().Be(existente.ETag);
        ModalidadesDaInscricaoDto modalidades = resultado.Value!.Avaliacao.Modalidades;
        modalidades.Derivada.Should().BeTrue("a modalidade sai das modalidades que a versão oferta");
        modalidades.Situacao!.Codigo.Should().Be("CONCORRE");
        modalidades.Itens.Select(static m => m.Codigo).Should().Equal(["AC"], "a única ofertada é a ampla, incondicional");
    }

    [Fact]
    public async Task Handle_InscricaoDoDono_DevolveEnviosDaInscricao()
    {
        (Inscricao inscricao, FluxoDaInscricaoDeTeste fluxo) = MontarLeitura();
        EnvioDeFormulario envio = new("DADOS", "INSCRICAO", Guid.CreateVersion7(), DivulgacaoDeTeste.Relogio.GetUtcNow());
        fluxo.Envios.PorInscricaoAsync(ProcessoId, inscricao.Id, Arg.Any<CancellationToken>()).Returns(new[] { envio });
        Result<InscricaoDto> resultado = await fluxo.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);
        resultado.Value!.FormulariosEnviados.Should().Equal(envio);
        await fluxo.Envios.Received(1).PorInscricaoAsync(ProcessoId, inscricao.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_InscricaoSemEnvios_DevolveListaVazia()
    {
        (_, FluxoDaInscricaoDeTeste fluxo) = MontarLeitura();
        Result<InscricaoDto> resultado = await fluxo.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);
        resultado.Value!.FormulariosEnviados.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_FalhaNaConsultaDeEnvios_PropagaExcecao()
    {
        (Inscricao inscricao, FluxoDaInscricaoDeTeste fluxo) = MontarLeitura();
        fluxo.Envios.PorInscricaoAsync(ProcessoId, inscricao.Id, Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<EnvioDeFormulario>>>(_ => throw new InvalidOperationException("Falha na leitura"));
        Func<Task> ler = async () => await fluxo.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);
        await ler.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Handle_InscricaoDoDono_ConsultaDocumentosDaCorrecao()
    {
        (Inscricao inscricao, FluxoDaInscricaoDeTeste fluxo) = MontarLeitura();
        Result<InscricaoDto> resultado = await fluxo.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await fluxo.Documentos.Received(1).ListarDocumentosDaCorrecaoAsync(inscricao.Id, Arg.Any<CancellationToken>());
    }
    private static Task<Result<InscricaoDto>> LerAsync(IConsultasDaInscricaoDoDono inscricoes, IUserContext usuario) =>
        new FluxoDaInscricaoDeTeste { Consultas = inscricoes, Usuario = usuario }
            .ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);

    private static (Inscricao, FluxoDaInscricaoDeTeste) MontarLeitura()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        Inscricao existente = Inscricao.Iniciar(ProcessoId, cpf, "conta-1", "https://issuer", versao.Id, RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        IConsultasDaInscricaoDoDono inscricoes = Substitute.For<IConsultasDaInscricaoDoDono>();
        inscricoes.ConfigurarLeituraDoDono(existente);
        return (existente, LeituraNaVersao(inscricoes, versao, configuracao));
    }

    private static FluxoDaInscricaoDeTeste LeituraNaVersao(IConsultasDaInscricaoDoDono inscricoes, VersaoConfiguracao versao, ConfiguracaoPublicada configuracao)
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarVersao(processos, codecs, versao, configuracao);
        return new FluxoDaInscricaoDeTeste
        {
            Consultas = inscricoes,
            Certames = DivulgacaoDeTeste.Certame(ProcessoId),
            Processos = processos,
            Codecs = codecs,
            Usuario = UsuarioComCpf(PersonasDeTeste.FernandaDrumond),
        };
    }

}
