namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Monta os serviços que o container entrega ao handler de salvar e o invoca, para os testes controlarem cada porta.</summary>
internal static class SalvarDeTeste
{
    internal static readonly Guid ProcessoId = Guid.CreateVersion7();

    internal static Inscricao NovaInscricao(Cpf cpf, string contaId, Guid versaoFormularioId) =>
        Inscricao.Iniciar(ProcessoId, cpf, contaId, "https://issuer", versaoFormularioId, RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;

    internal static IUserContext UsuarioComCpf(Cpf cpf, string contaId = "conta-1")
    {
        IUserContext contexto = Substitute.For<IUserContext>();
        contexto.Cpf.Returns(cpf.Valor);
        contexto.NomeCompleto.Returns(PersonasDeTeste.NomeFernandaDrumond);
        contexto.UserId.Returns(contaId);
        contexto.Issuer.Returns("https://issuer");
        return contexto;
    }

    internal static (VersaoConfiguracao Versao, ConfiguracaoPublicada Configuracao) MontarVersaoComItem(
        DadoColetado item, IReadOnlyList<GrupoColetado>? grupos = null)
    {
        ProcessoSeletivo processoBase = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — Salvar rascunho");
        processoBase.DefinirItens([item], grupos: grupos).IsSuccess.Should().BeTrue();

        // A definição avaliável só reconhece um item que esteja numa página de um FORMULÁRIO
        // (o recorte filtra por página de FormularioProcesso, não por EtapaProcesso do
        // certame) — por isso o grafo leva processoBase.Formularios, que FormularioDeTeste.DefinirItens
        // já colocou o item dentro da seção "DADOS" do formulário de inscrição.
        return (DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId), DivulgacaoDeTeste.ConfiguracaoDe(processoBase));
    }

    internal static Func<IUserContext, RascunhoDoCandidato> Rascunho(
        IConsultasDaInscricaoDoDono consultas, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs, TimeProvider relogio, ICorrecaoPendenteRepository? repositorio = null)
    {
        ICertameDivulgadoRepository certames = DivulgacaoDeTeste.Certame(ProcessoId);
        IResolvedorFusoInstitucional fuso = DivulgacaoDeTeste.Fuso();
        ICorrecaoPendenteRepository correcoes = repositorio ?? Substitute.For<ICorrecaoPendenteRepository>();
        if (repositorio is null) correcoes.ObterDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => new CorrecoesDaInscricao(chamada.ArgAt<Guid>(0), new Dictionary<string, Guid>(StringComparer.Ordinal), []));
        return usuario => new RascunhoDoCandidato(
            new InscricaoAtivaDoCandidato(new InscricaoDoDono(consultas, usuario)), new PeriodoDaInscricaoResolver(processos, codecs, fuso),
            new VersaoDaInscricaoResolver(processos, codecs), new ContextoDaVersaoFixadaResolver(processos, codecs), fuso, relogio, correcoes);
    }

    internal static Task<Result<InscricaoDto>> Handle(
        SalvarInscricaoCommand command, Func<IUserContext, RascunhoDoCandidato> rascunho, IInscricaoRepository inscricoes,
        IUnitOfWork unitOfWork, IUserContext usuario, IConferenciaEnderecoGeo? conferencia = null, ICorrecaoPendenteRepository? correcoes = null) =>
        HandleComPrazo(command, rascunho, inscricoes, unitOfWork, usuario, conferencia, (correcoes, null));

    internal static Task<Result<InscricaoDto>> HandleComPrazo(
        SalvarInscricaoCommand command, Func<IUserContext, RascunhoDoCandidato> rascunho, IInscricaoRepository inscricoes,
        IUnitOfWork unitOfWork, IUserContext usuario, IConferenciaEnderecoGeo? conferencia,
        (ICorrecaoPendenteRepository? Correcoes, PrazoDoFormularioResolver? Prazo) servicos)
    {
        IConferenciaEnderecoGeo geo = conferencia ?? Substitute.For<IConferenciaEnderecoGeo>();
        return SalvarInscricaoCommandHandler.Handle(
            command, rascunho(usuario), new SalvamentoDoRascunho(new ConferenciaDoPedidoDoRascunho(new ConferenciaDoEnderecoDaInscricao(geo)), inscricoes, unitOfWork),
            new SalvamentoDaCorrecao(new ConferenciaDoPedidoDoRascunho(new ConferenciaDoEnderecoDaInscricao(geo)), inscricoes, servicos.Correcoes ?? Substitute.For<ICorrecaoPendenteRepository>(), unitOfWork,
                servicos.Prazo ?? new PrazoDoFormularioResolver(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>())),
            new RespostaDoRascunho(new VisaoDaInscricaoDoCandidato(Substitute.For<ICorrecaoPendenteRepository>(), new DocumentosEnviadosDaInscricao(Substitute.For<IDocumentoDaInscricaoRepository>(), NSubstitute.Substitute.For<Unifesspa.UniPlus.Selecao.Domain.Interfaces.ICorrecaoPendenteRepository>(), new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()), Substitute.For<IEnviosDeFormulario>()), new PreparacaoDaAvaliacaoDaInscricao(geo), DivulgacaoDeTeste.Enderecos()),
            usuario, CancellationToken.None);
    }
}
