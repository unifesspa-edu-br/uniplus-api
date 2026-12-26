namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As consultas da agenda, por quem agenda ou por quem está designado à banca, sobre as sessões que o teste declarar.</summary>
internal sealed class CenarioDasConsultasDaAgenda
{
    internal static readonly PaginaPedida PrimeiraPagina = new(null, null, 20, PaginationDirection.Next, IncluirTotal: false);
    private readonly DecisoesDeAcessoDeTeste _acesso;
    private readonly Dictionary<Guid, string> _numeros = [];

    /// <param name="permissao">A permissão pela qual a pessoa entrou.</param>
    /// <param name="forma">A forma da sessão que a banca declara.</param>
    /// <param name="outras">As outras permissões que ela tem.</param>
    internal CenarioDasConsultasDaAgenda(PermissaoSelecao permissao, string? forma = "PRESENCIAL", params PermissaoSelecao[] outras)
    {
        Agenda = new(forma);
        Presencas = new(Agenda);
        Parametros = new(Leituras);
        _acesso = new DecisoesDeAcessoDeTeste("servidora", [permissao, .. outras]).DesignadaA(Agenda.Banca.BancaId);
        ResourceContext banca = Agenda.Ato.Recurso(Agenda.Banca.ProcessoSeletivoId, permissao.Requisito.Sensibilidade).Value!;
        Acesso = new(Agenda.Ato, (DecisaoPermitida)_acesso.Decidir(permissao.Requisito, banca));
        Identificacao.LerNomesAsync(default, default!, default).ReturnsForAnyArgs(
            chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(id => id, NomeDe));
        Reader.LerNumerosAsync(default!, default).ReturnsForAnyArgs(
            chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(id => id, id => _numeros[id]));
        Mostrar();
        MostrarPresencas();
    }

    internal CenarioDaAgendaDeTeste Agenda { get; }
    internal CenarioDasPresencas Presencas { get; }
    internal ParametrosDaEntrevistaEmMemoria Parametros { get; }
    internal List<string> Leituras { get; } = [];
    internal AcessoAAgendaDasBancas Acesso { get; private set; }
    internal IAgendaDasBancasReader Reader { get; } = Substitute.For<IAgendaDasBancasReader>();
    internal ICadastrosDaBancaReader Cadastros { get; } = Substitute.For<ICadastrosDaBancaReader>();
    internal IIdentificacaoDasInscricoes Identificacao { get; } = Substitute.For<IIdentificacaoDasInscricoes>();
    internal IVerificadorDeAcesso Verificador => _acesso.Verificador;

    /// <summary>Quem lê quem está na banca passa a ser a permissão dada, como o filtro faz com quem entrou só para marcar.</summary>
    internal void LerPor(PermissaoSelecao permissao) => Acesso = Acesso with
    {
        DecisaoDaLeitura = (DecisaoPermitida)_acesso.Decidir(
            permissao.Requisito, Agenda.Ato.Recurso(Agenda.Banca.ProcessoSeletivoId, permissao.Requisito.Sensibilidade).Value!),
    };

    /// <summary>O nome de exibição que a leitura dos nomes devolve para a inscrição.</summary>
    internal static string NomeDe(Guid inscricaoId) => $"Pessoa de Exemplo {inscricaoId:N}";

    internal ParticipacaoNaSessao Participacao(SessaoAgendada sessao, string numero, bool vigente = true)
    {
        ParticipacaoNaSessao participacao = new(sessao.Id, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), vigente);
        _numeros.Add(participacao.InscricaoId, numero);
        return participacao;
    }

    /// <summary>Uma sessão marcada nesta chamada, com as participações que o teste declarar.</summary>
    internal SessaoNaAgenda Sessao(DadosDaSessaoNoPedido dados, params (string Numero, bool Vigente)[] participacoes)
    {
        SessaoAgendada sessao = Agenda.NovaSessao(dados).Sessao;
        return new(sessao, [.. participacoes.Select(participacao => Participacao(sessao, participacao.Numero, participacao.Vigente))]);
    }

    internal void Mostrar(params SessaoNaAgenda[] sessoes) => Reader.ListarSessoesAsync(default!, default)
        .ReturnsForAnyArgs(new PaginaDaAgenda<SessaoNaAgenda>(sessoes, null, null));

    /// <summary>A unidade define a tolerância de atraso da pessoa candidata na análise da banca.</summary>
    internal void InformarTolerancia(int minutos, DateTimeOffset instante) => Parametros.Definicoes.Add(DefinicaoDosParametrosDaEntrevista.Registrar(
        Agenda.Banca.ProcessoSeletivoId, Agenda.Banca.BancaId, Parametros.Definicoes.LastOrDefault(),
        ParametrosDaEntrevista.Conferir(30, minutos, null, null).Value!, CenarioDaAgendaDeTeste.Presidencia, instante));

    /// <summary>O registro que vale em cada participação, como a leitura o devolve.</summary>
    internal void MostrarPresencas(params PresencaNaAgenda[] presencas)
    {
        Reader.ListarPresencasAsync(default!, default).ReturnsForAnyArgs(presencas);
        Reader.ListarImpedidasDeRemarcarAsync(default!, default).ReturnsForAnyArgs(
            [.. presencas.Where(presenca => presenca.Situacao == SituacaoDaPresenca.Falta).Select(presenca => presenca.ParticipacaoId)]);
    }

    internal void MostrarSemSessao(params ConvocacaoSemSessao[] convocacoes) => Reader.ListarConvocacoesSemSessaoAsync(default!, default)
        .ReturnsForAnyArgs(new PaginaDaAgenda<ConvocacaoSemSessao>(convocacoes, null, null));

    internal void FalharNoRegistro() => Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
        .ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException());

    internal Task<PaginaDaAgenda<SessaoAgendadaDto>> ListarAsync(Guid? chamadaId = null) => ListarSessoesDaBancaQueryHandler.Handle(
        new(Agenda.Banca.ProcessoSeletivoId, Acesso, chamadaId, PrimeiraPagina),
        new ListagemDasSessoes(Reader, Agenda.Chamadas(), Pessoas(), Agenda.Relogio, Agenda.Cadastros,
            new(Agenda.Processos, Agenda.Codecs, Parametros)), CancellationToken.None);

    private LeituraDasPessoasDaPagina Pessoas() => new(Verificador, new(Verificador), Identificacao,
        new(Reader, Presencas.SituacaoDaBanca(), Presencas.MotivosDaFalta()), Reader);

    internal Task<PaginaDaAgenda<ConvocacaoSemSessaoDto>> ListarSemSessaoAsync(Guid? chamadaId = null) =>
        ListarConvocacoesSemSessaoQueryHandler.Handle(new(Agenda.Banca.ProcessoSeletivoId, Acesso, chamadaId, PrimeiraPagina), Reader, new(new(Verificador), Identificacao), CancellationToken.None);

    internal Task<ResumoDasSessoesDto> ResumirAsync() => ObterResumoDasSessoesQueryHandler.Handle(new(Agenda.Banca.ProcessoSeletivoId, Agenda.Ato),
        new ResumoDasSessoes(Cadastros, Agenda.Chamadas(), Agenda.Configuracoes(), Presencas.MotivosDaFalta()), CancellationToken.None);

    internal Task<Result<LinksDaSessaoDto>> AbrirLinksAsync(Guid sessaoId) => ObterLinksDaSessaoQueryHandler.Handle(
        new(Acesso, sessaoId), new AberturaDosLinksDaSessao(Agenda.Agenda, Verificador, Agenda.Cifrador), CancellationToken.None);

    /// <summary>Confere que houve um só registro, das inscrições dadas, pela permissão que deu o acesso.</summary>
    internal Task ConferirRegistroAsync(string tipo, bool ehInscricao, params Guid[] ids) =>
        ConferirRegistroPorAsync(Acesso.Decisao.Requisito.Permissao, tipo, ehInscricao, ids);

    internal Task ConferirRegistroPorAsync(string permissao, string tipo, bool ehInscricao, params Guid[] ids) => Verificador.Received(1).RegistrarParaCadaAsync(
        Arg.Is<DecisaoPermitida>(decisao => decisao.Requisito.Permissao == permissao), tipo, Arg.Is<IReadOnlyCollection<Guid>>(registradas => registradas.OrderBy(id => id).SequenceEqual(ids.OrderBy(id => id))),
        ehInscricao, Arg.Any<CancellationToken>());
}
