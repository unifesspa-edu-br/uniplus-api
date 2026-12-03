namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A consulta prévia do candidato (ADR-0143) avalia a oferta que ele tem no seletor, ainda sem salvar:
/// ela vale mais do que a gravada na inscrição, e, nula, é o seletor sem oferta — nunca a gravada.
/// </summary>
public sealed class AvaliarInscricaoQueryHandlerTests
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();
    private static readonly Guid OfertaA = Guid.CreateVersion7();
    private static readonly Guid OfertaB = Guid.CreateVersion7();

    [Fact(DisplayName = "A oferta do corpo vale mais do que a gravada: quem escolheu a oferta A na tela não vê a modalidade que só a oferta B tem")]
    public async Task Handle_OfertaNoCorpo_PrevaleceSobreAGravada()
    {
        AvaliacaoDaInscricaoDto naTela = await AvaliarAsync(gravada: OfertaB, noCorpo: OfertaA);

        naTela.Modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC");
    }

    [Fact(DisplayName = "Oferta nula no corpo é o seletor desmarcado: a avaliação não volta para a oferta gravada")]
    public async Task Handle_OfertaNulaNoCorpo_NaoUsaAGravada()
    {
        AvaliacaoDaInscricaoDto semOferta = await AvaliarAsync(gravada: OfertaA, noCorpo: null);

        semOferta.Modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC", "AC_FEM");
    }

    [Theory]
    [InlineData(null, "O token não traz o claim cpf — só um candidato autenticado com CPF pode consultar a inscrição.")]
    [InlineData("inválido", "O claim cpf do token não é um CPF válido.")]
    public async Task Handle_CpfAusenteOuInvalido_RecusaSemConsultar(string? cpf, string mensagem)
    {
        FluxoDaInscricaoDeTeste fluxo = MontarAvaliacao(null);
        fluxo.Usuario.Cpf.Returns(cpf);
        AvaliacaoDaInscricaoRequest corpo = new(null, null);
        Result<AvaliacaoDaInscricaoDto> resultado = await fluxo.AvaliarAsync(new AvaliarInscricaoQuery(ProcessoId, corpo), CancellationToken.None);
        resultado.Error!.Code.Should().Be("Inscricao.CpfAusenteNoToken");
        resultado.Error.Message.Should().Be(mensagem);
        fluxo.Inscricoes.ReceivedCalls().Should().BeEmpty();
    }

    private static async Task<AvaliacaoDaInscricaoDto> AvaliarAsync(Guid? gravada, Guid? noCorpo)
    {
        FluxoDaInscricaoDeTeste fluxo = MontarAvaliacao(gravada);
        AvaliacaoDaInscricaoRequest corpo = new(
            new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                [OfertasDeTeste.DadoDaAcaoAfirmativa] = JsonSerializer.SerializeToElement(OfertasDeTeste.ValorDaAcaoAfirmativa),
            }, null, noCorpo);
        Result<AvaliacaoDaInscricaoDto> resultado = await fluxo.AvaliarAsync(new AvaliarInscricaoQuery(ProcessoId, corpo), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static FluxoDaInscricaoDeTeste MontarAvaliacao(Guid? gravada)
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracaoBase) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        ConfiguracaoPublicada configuracao = OfertasDeTeste.ComDistribuicao(
            configuracaoBase, OfertasDeTeste.Distribuicao(OfertaA, "AC"), OfertasDeTeste.Distribuicao(OfertaB, "AC", "AC_FEM"));
        Inscricao inscricao = Inscricao.Iniciar(ProcessoId, cpf, "conta-1", "https://issuer", versao.Id, RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        SalvarOferta(inscricao, gravada, configuracao);
        IConsultasDaInscricaoDoDono inscricoes = Substitute.For<IConsultasDaInscricaoDoDono>();
        inscricoes.ConfigurarLeituraDoDono(inscricao);
        return FluxoNaVersao(inscricoes, versao, configuracao, cpf);
    }

    private static void SalvarOferta(Inscricao inscricao, Guid? gravada, ConfiguracaoPublicada configuracao)
    {
        if (gravada is { } oferta)
        {
            inscricao.Salvar(PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(oferta, null), new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []), ContextoDaVersaoFixadaResolver.Admitidas(configuracao) with { NomeCivilDoLogin = PersonasDeTeste.NomeFernandaDrumond }, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        }
    }

    private static FluxoDaInscricaoDeTeste FluxoNaVersao(IConsultasDaInscricaoDoDono inscricoes, VersaoConfiguracao versao, ConfiguracaoPublicada configuracao, Cpf cpf)
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarVersao(processos, codecs, versao, configuracao);
        return new FluxoDaInscricaoDeTeste
        {
            Consultas = inscricoes,
            Processos = processos,
            Codecs = codecs,
            Certames = DivulgacaoDeTeste.Certame(ProcessoId),
            Usuario = Usuario(cpf),
        };
    }

    private static IUserContext Usuario(Cpf cpf)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns(cpf.Valor);
        usuario.UserId.Returns("conta-1");
        return usuario;
    }
}
