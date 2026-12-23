namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Assume um cadastro com os repositórios reais, dentro de uma transação que o teste confirma quando quer. A permissão é dada como concedida:
/// quem recusa a pessoa sem designação é a leitura do banco feita depois dos bloqueios.
/// </summary>
internal static class AssuncaoNaTransacaoDeTeste
{
    internal static readonly IOptions<TravaDoProcessoOptions> Espera =
        Options.Create(new TravaDoProcessoOptions { EsperaMaxima = ApoioDoBloqueioDaBanca.EsperaMaxima });

    internal static async Task<Result<CadastroAssumidoDto>> AssumirAsync(
        TransacaoQueRetemBloqueios transacao, CenarioDeCadastrosDaBanca cenario, PessoaDaBanca pessoa, Guid cadastro)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(transacao.Contexto, Espera);
        ConfiguracaoVigenteDoProcesso configuracoes = new(processos, ExemploDeProcessoSeletivo.Registro);
        DesignacoesDeQuemAvaliaRepository designacoes = new(transacao.Contexto, Espera);
        AvaliacoesDaConvocacaoRepository avaliacoes = new(transacao.Contexto, Espera);
        (_, _, _, IUnitOfWork unidade) = ApoioDoBloqueioDaBanca.Colaboradores(transacao, cenario.Banca);
        AssumirCadastroCommand comando = new(cenario.ProcessoId, await AtoDeAssumirAsync(configuracoes, cenario), cadastro);
        return await AssumirCadastroCommandHandler.Handle(comando,
            new(processos, ApoioDoBloqueioDaBanca.Repositorio(transacao, ApoioDoBloqueioDaBanca.EsperaMaxima), designacoes, avaliacoes),
            new(new(Verificador(), designacoes), new(processos, new(avaliacoes, configuracoes), avaliacoes, DoMomento(transacao, processos),
                new(new CadastrosDaBancaReader(transacao.Contexto), designacoes)), avaliacoes, unidade),
            new AutoriaDoAto(Usuario(pessoa), TimeProvider.System), CancellationToken.None);
    }

    internal static InicioDaAnaliseDaConvocacao Inicio(TransacaoQueRetemBloqueios transacao, ProcessoSeletivoRepository processos) => new(
        new ChamadasPublicadasReader(transacao.Contexto), processos, ExemploDeProcessoSeletivo.Registro, CenarioDeInscricaoPublicada.Fuso());

    private static ConferenciaDoMomentoDeAssumir DoMomento(TransacaoQueRetemBloqueios transacao, ProcessoSeletivoRepository processos) => new(
        new(new ConvocacaoReader(transacao.Contexto, TimeProvider.System), processos, ExemploDeProcessoSeletivo.Registro),
        Preenchimentos(transacao.Contexto), Inicio(transacao, processos));

    private static PreenchimentoDaConvocacaoRepository Preenchimentos(UniPlusDbContext contexto)
    {
        ValorGravadoDaResposta valores = new(ApoioDoBloqueioDaBanca.Cifra(), new RespostasCifradasLidas());
        return new(contexto, valores, new ArquivosAApagarRepository(contexto),
            new HistoricoDasRespostasNoEnvio(new HistoricoDaInscricaoRepository(contexto), valores), TimeProvider.System);
    }

    private static async Task<AtoAutorizadoDaBanca> AtoDeAssumirAsync(ConfiguracaoVigenteDoProcesso configuracoes, CenarioDeCadastrosDaBanca cenario) =>
        await new ResolvedorDoAtoDaBancaDaEtapa(configuracoes, TimeProvider.System).ResolverParaAssumirAsync(
            cenario.ProcessoId, cenario.Banca.FaseId, cenario.Banca.EtapaId!.Value, cenario.Banca.BancaId, CancellationToken.None)
        ?? throw new InvalidOperationException("Ninguém assume cadastros na banca do cenário.");

    internal static async Task<AtoAutorizadoDaBanca> AtoAsync(ConfiguracaoVigenteDoProcesso configuracoes, CenarioDeCadastrosDaBanca cenario) =>
        await new ResolvedorDoAtoDaBancaDaEtapa(configuracoes, TimeProvider.System).ResolverAsync(
            cenario.ProcessoId, cenario.Banca.FaseId, cenario.Banca.EtapaId!.Value, cenario.Banca.BancaId, CancellationToken.None)
        ?? throw new InvalidOperationException("A banca do cenário não avalia cadastros.");

    private static IVerificadorDeAcesso Verificador()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Permitido, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));
        return verificador;
    }

    internal static IUserContext Usuario(PessoaDaBanca pessoa)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(pessoa.Emissor);
        usuario.UserId.Returns(pessoa.ContaId);
        return usuario;
    }
}
