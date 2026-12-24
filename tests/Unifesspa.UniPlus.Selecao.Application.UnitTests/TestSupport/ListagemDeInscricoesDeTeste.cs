namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.InscricoesDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class ListagemDeInscricoesDeTeste
{
    public static readonly Guid ProcessoId = Guid.CreateVersion7();
    public static readonly Guid Curso = Guid.CreateVersion7();
    public static readonly Guid VersaoDoProcesso = Guid.CreateVersion7();
    public static readonly string CodigoPessoais = PermissaoSelecao.DadosPessoaisConsultar.Codigo;
    public static readonly string CodigoAcesso = PermissaoSelecao.InscricoesConsultar.Codigo;
    public static readonly string CodigoRevelar = PermissaoSelecao.DadosIdentificadoresRevelar.Codigo;
    public static readonly string CodigoSensiveis = PermissaoSelecao.DadosSensiveisConsultar.Codigo;
    public static readonly string CodigoPublicos = PermissaoSelecao.DadosPublicosConsultar.Codigo;
    public static readonly string CodigoIdentificadores = PermissaoSelecao.DadosIdentificadoresConsultar.Codigo;

    private readonly IProcessoSeletivoRepository _processos;
    private readonly IRegistroCodecsEnvelope _codecs;
    public IRegistroCodecsEnvelope Codecs => _codecs;
    public readonly IInscricaoRepository Inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IDecisoesDaRequisicao _requisicao = Substitute.For<IDecisoesDaRequisicao>();

    public ListagemDeInscricoesDeTeste() => (_processos, _codecs) = ProcessoComDadosDoNome(("NOME", "PESSOAL"));

    public static (IProcessoSeletivoRepository, IRegistroCodecsEnvelope) ProcessoComDadosDoNome(params (string Codigo, string Classificacao)[] dados)
    {
        InscricaoAdministrativaDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, processoId: ProcessoId);
        foreach ((string codigo, string classificacao) in dados)
        {
            cenario.Dado(codigo, classificacao, TipoDeCampo.Texto, null);
        }

        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        return (mundo.Processos, mundo.Codecs);
    }

    public static IProcessoSeletivoRepository ProcessoSemVersoes()
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterUnidadeENomeAsync(ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "PSR 2027"));
        processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([]);
        return processos;
    }

    public void PaginarComNomeLido(string nome) => Inscricoes.ListarEnviadasDoProcessoAsync(
        ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
        .Returns(chamada => ((IReadOnlyList<ResumoDaInscricaoDoProcesso>)[Resumo(1) with { Nome = chamada.ArgAt<DadosPessoaisLidosNaListagem>(5).Nome ? nome : null }],
            ((string SortKey, Guid Id)?)null, ((string SortKey, Guid Id)?)null));

    public async Task LeuAPaginaAsync(bool lerNome, bool lerCpf) => await Inscricoes.Received(1).ListarEnviadasDoProcessoAsync(
        ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Is<DadosPessoaisLidosNaListagem>(d => d.Nome == lerNome && d.Cpf == lerCpf && d.VersoesDoNome != null && (lerNome || !d.VersoesDoNome.Any())), Arg.Any<CancellationToken>());

    public (IProcessoSeletivoRepository, IRegistroCodecsEnvelope) DuasVersoesComOfertas()
    {
        (VersaoConfiguracao Versao, Result<EnvelopeReidratado> Envelope) primeira = VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", VersoesDoNomeDeTeste.Hipotese);
        (VersaoConfiguracao Versao, Result<EnvelopeReidratado> Envelope) segunda = VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", VersoesDoNomeDeTeste.Hipotese);
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId, primeira, segunda);
        Guid ofertaDaPrimeira = VersoesDoNomeDeTeste.OfertaDa(primeira.Envelope);
        Guid ofertaDaSegunda = VersoesDoNomeDeTeste.OfertaDa(segunda.Envelope);
        Paginar([
            Resumo(1) with { VersaoFormularioId = primeira.Versao.Id, OfertaCursoId = ofertaDaPrimeira, OfertaCursoSegundaOpcaoId = ofertaDaSegunda },
            Resumo(2) with { VersaoFormularioId = segunda.Versao.Id, OfertaCursoId = ofertaDaSegunda },
        ]);

        return (processos, codecs);
    }

    public Task<ListarInscricoesDoProcessoResult> Listar(DecisoesDeAcessoDeTeste persona) => Listar(persona, _processos, _codecs);

    public async Task<ListarInscricoesDoProcessoResult> Listar(
        DecisoesDeAcessoDeTeste persona, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) =>
        (await Responder(persona, processos, codecs)).Value!;

    public Task<Result<ListarInscricoesDoProcessoResult>> Responder(DecisoesDeAcessoDeTeste persona) => Responder(persona, _processos, _codecs);

    public ProjetorDaListagemDeInscricoes Projetor(
        DecisoesDeAcessoDeTeste persona, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) =>
        new(new ProjetorDeItens(persona.Verificador, _requisicao), new PortaDePermissaoPorPar<PermissaoSelecao>(), processos, codecs,
            new AcessoAsInscricoesExibidas(persona.Verificador));

    private Task<Result<ListarInscricoesDoProcessoResult>> Responder(
        DecisoesDeAcessoDeTeste persona, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) =>
        ListarInscricoesDoProcessoQueryHandler.Handle(
            new ListarInscricoesDoProcessoQuery(ProcessoId, null, null, 100, PaginationDirection.Next),
            Projetor(persona, processos, codecs), processos, Inscricoes, CancellationToken.None);

    public void Paginar(IReadOnlyList<ResumoDaInscricaoDoProcesso> pagina) =>
        Inscricoes.ListarEnviadasDoProcessoAsync(
                ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns((pagina, ((string SortKey, Guid Id)?)null, ((string SortKey, Guid Id)?)null));

    public static ResumoDaInscricaoDoProcesso Resumo(int numero) => new(
        Guid.CreateVersion7(), $"{numero:000000}", SituacaoInscricao.Enviada, VersaoDoProcesso, Curso, null,
        PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.FernandaDrumond, DateTimeOffset.UtcNow);
}
