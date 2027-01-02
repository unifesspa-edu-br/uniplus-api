namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AssuncaoNaTransacaoDeTeste;

/// <summary>
/// Atribui cadastros com os repositórios reais, dentro de uma transação que o teste confirma quando quer. A concessão da permissão é dada
/// como existente; se a pessoa conduz a banca, a consulta real responde, na mesma transação.
/// </summary>
internal static class AtribuicaoNaTransacaoDeTeste
{
    internal static async Task<Result<CadastrosAtribuidosDto>> AtribuirAsync(TransacaoQueRetemBloqueios transacao,
        CenarioDeCadastrosDaBanca cenario, PessoaDaBanca quemConduz, Guid destino, params Guid[] cadastros)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(transacao.Contexto, Espera);
        ConfiguracaoVigenteDoProcesso configuracoes = new(processos, ExemploDeProcessoSeletivo.Registro);
        DesignacoesDeQuemAvaliaRepository designacoes = new(transacao.Contexto, Espera);
        AvaliacoesDaConvocacaoRepository avaliacoes = new(transacao.Contexto, Espera);
        ConferenciaDaAtribuicao conferencia = Conferencia(transacao, processos, configuracoes, designacoes, avaliacoes);
        (_, _, _, IUnitOfWork unidade) = ApoioDoBloqueioDaBanca.Colaboradores(transacao, cenario.Banca);
        IVerificadorDeAcesso verificador = Verificador(new(transacao.Contexto, new LugarDaBancaNaVersao(configuracoes)), quemConduz);
        return await AtribuirCadastrosCommandHandler.Handle(
            new(cenario.ProcessoId, await AtoDeAssumirAsync(configuracoes, cenario), cadastros, destino, "Redistribuição de teste."),
            new PreparoDaAtribuicao(new CifradorDeTextoSensivel(ApoioDoBloqueioDaBanca.Cifra()), avaliacoes),
            new TravasDoCadastro(processos, ApoioDoBloqueioDaBanca.Repositorio(transacao, ApoioDoBloqueioDaBanca.EsperaMaxima), designacoes, avaliacoes),
            new AtribuicaoAPessoaEscolhida(verificador, conferencia, avaliacoes, unidade),
            new AutoriaDoAto(Usuario(quemConduz), TimeProvider.System), CancellationToken.None);
    }

    private static ConferenciaDaAtribuicao Conferencia(TransacaoQueRetemBloqueios transacao, ProcessoSeletivoRepository processos,
        ConfiguracaoVigenteDoProcesso configuracoes, DesignacoesDeQuemAvaliaRepository designacoes, AvaliacoesDaConvocacaoRepository avaliacoes) =>
        new(processos, new ConferenciaDoDestino(designacoes, new InscricaoDoSujeitoNoProcesso(transacao.Contexto)),
            new ConferenciaDosCadastros(configuracoes, avaliacoes, Inicio(transacao, processos), DoMomento(transacao, processos)));

    /// <summary>Permite o que a consulta real diz que a pessoa pode, por conduzir a banca naquele momento.</summary>
    internal static IVerificadorDeAcesso Verificador(ConsultaDasDesignacoesNaBanca designacoes, PessoaDaBanca pessoa)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(chamada => DecidirAsync(designacoes, pessoa, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()!));
        return verificador;
    }

    private static async Task<DecisaoDeAcesso> DecidirAsync(ConsultaDasDesignacoesNaBanca designacoes, PessoaDaBanca pessoa,
        PermissionRequirement permissao, ResourceContext recurso)
    {
        bool conduz = await designacoes.ConduzOTrabalhoDaBancaAsync(
            pessoa.Emissor, pessoa.ContaId, recurso.ProcessoId!.Value, recurso.Banca!, DateTimeOffset.UtcNow, CancellationToken.None);
        return DecisaoDeAcessoDeTeste.Tomada(conduz ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado, permissao, recurso);
    }
}
