namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ManifestacoesDeInteresse;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A lista das confirmações da 1ª chamada de um processo publicado, na fase conduzida por <see cref="UnidadeDaFase"/>.
/// </summary>
internal sealed class CenarioDaListaDasManifestacoes
{
    internal static readonly Guid UnidadeDaFase = UnidadesDeTeste.Ceps.OrigemId;
    internal static readonly (string, Guid) Seguinte = ("seguinte", Guid.CreateVersion7());

    private readonly CenarioDoPrazoDaManifestacao _publicado = new();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly InscricaoAdministrativaDeTeste.Mundo _versaoDasInscricoes;
    private readonly VersaoConfiguracao _versao;
    private readonly PrazoDaManifestacaoDeInteresse _prazo;
    private readonly List<ManifestacaoDeInteresseRecebida> _pagina = [];
    private readonly List<ResumoDaInscricaoDoProcesso> _resumos = [];

    internal CenarioDaListaDasManifestacoes()
    {
        _prazo = _publicado.ComPrazo(1, -5, 5);
        _versaoDasInscricoes = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond, processoId: ProcessoId).Montar();
        _versao = _versaoDasInscricoes.Processos.ObterVersoesAsync(ProcessoId, default).Result[0];
        _versaoDasInscricoes.Processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([_versao]);
        Oferta = ContextoDaVersaoFixadaResolver.OfertasDaVersao(_versaoDasInscricoes.Codecs.Reidratar(_versao).Value!.Configuracao).Single();
        Confirmacoes.ListarDaChamadaAsync(ProcessoId, NumeroDaChamada.Criar(1).Value!, "depois", Arg.Any<Guid?>(), 20, PaginationDirection.Next, Arg.Any<CancellationToken>())
            .Returns(_ => (_pagina.ToList(), null, Seguinte));
        _inscricoes.ObterResumosAsync(ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(Nome: false, Cpf: false), Arg.Any<CancellationToken>())
            .Returns(_ => _resumos.ToList());
    }

    internal Guid ProcessoId => _publicado.ProcessoId;
    internal Guid FaseSemChamadas => _publicado.FaseSemChamadas.Id;
    internal Guid OutraFaseComChamadas => _publicado.OutraFaseComChamadas.Id;
    internal OfertaDeCursoCertameDto Oferta { get; }
    internal IManifestacoesDeInteresseRepository Confirmacoes { get; } = Substitute.For<IManifestacoesDeInteresseRepository>();
    internal IFaseNaVersaoVigente Fases { get; } = Substitute.For<IFaseNaVersaoVigente>();
    internal IConsultaDoVinculoDasInscricoes Vinculos { get; } = Substitute.For<IConsultaDoVinculoDasInscricoes>();

    internal void ComDependenciaDoVinculo(bool depende)
    {
        FaseNaVersaoVigente fase = new(_publicado.FaseComChamadas.Chave, true, Guid.CreateVersion7(), [], null, depende);
        Fases.LerAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Result<FaseNaVersaoVigente>.Success(fase));
    }

    internal Task<Result<VinculosDasManifestacoesDaChamada>> ListarVinculosAsync(DecisoesDeAcessoDeTeste pessoa) =>
        new ListarVinculosDasManifestacoesDaChamadaQueryHandler(
            new(_publicado.Configuracoes, pessoa.Verificador, _publicado.Relogio), _publicado.Prazos, Confirmacoes,
            new(new ProjetorDeItens(pessoa.Verificador, Substitute.For<IDecisoesDaRequisicao>()), new(pessoa.Verificador), new PortaDePermissaoPorPar<PermissaoSelecao>()),
            Fases, Vinculos, _publicado.Relogio)
        .Handle(new(ProcessoId, _publicado.FaseComChamadas.Id, 1, "depois", Guid.CreateVersion7(), 20, PaginationDirection.Next), CancellationToken.None);

    /// <summary>Uma pessoa com permissões na unidade da fase, e só nela.</summary>
    internal static DecisoesDeAcessoDeTeste Pessoa(params PermissaoSelecao[] permissoes)
    {
        DecisoesDeAcessoDeTeste pessoa = new("betina.neves", permissoes);
        return permissoes.Aggregate(pessoa, static (atual, permissao) => atual.NaUnidade(permissao, UnidadeDaFase));
    }

    internal ManifestacaoDeInteresseRecebida Confirmada(string numero, Guid? segundaOpcao = null, Guid? listaDeEspera = null)
    {
        Guid inscricaoId = Guid.CreateVersion7();
        ManifestacaoDeInteresseRecebida confirmacao = ManifestacaoDeInteresseRecebida.Registrar(
            _prazo, inscricaoId, "conta-da-candidata", _prazo.Inicio.AddMinutes(_pagina.Count));
        _pagina.Add(confirmacao);
        _resumos.Add(new(inscricaoId, numero, SituacaoInscricao.Enviada, _versao.Id, Oferta.OfertaCursoOrigemId, segundaOpcao, null, null, null)
        {
            OfertaCursoListaDeEsperaId = listaDeEspera,
        });
        return confirmacao;
    }

    internal Task<Result<ManifestacoesDaChamada>> ListarAsync(DecisoesDeAcessoDeTeste pessoa, int chamada = 1, Guid? faseId = null) =>
        new ListarManifestacoesDaChamadaQueryHandler(
            new(_publicado.Configuracoes, pessoa.Verificador, _publicado.Relogio), _publicado.Prazos, Confirmacoes,
            new(new ProjetorDeItens(pessoa.Verificador, Substitute.For<IDecisoesDaRequisicao>()), new(pessoa.Verificador), new PortaDePermissaoPorPar<PermissaoSelecao>()),
            new(_inscricoes, new ContextoDaVersaoFixadaResolver(_versaoDasInscricoes.Processos, _versaoDasInscricoes.Codecs)))
        .Handle(new(ProcessoId, faseId ?? _publicado.FaseComChamadas.Id, chamada, "depois", Guid.CreateVersion7(), 20, PaginationDirection.Next), CancellationToken.None);
}
