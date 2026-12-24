namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Quem lê as publicações de um processo: a unidade dona, as fases da versão publicada e o que o ponto de decisão responde a
/// cada permissão em cada unidade. O que não foi concedido é negado, e os registros são os que a política de registro grava.
/// </summary>
internal sealed class CenarioDoAcessoAsPublicacoes
{
    private readonly Guid _processoId;
    private readonly Dictionary<(string Permissao, Guid Unidade), ResultadoDoAcesso> _desfechos = [];
    private readonly List<RegistroDecisaoAcesso> _registrados = [];

    internal CenarioDoAcessoAsPublicacoes(Guid processoId)
    {
        _processoId = processoId;
        Donas.DoProcessoAsync(processoId, Arg.Any<CancellationToken>()).Returns(UnidadeDona);
        Fases.DoProcessoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        Verificador.AvaliarAsync(default!, default, default)
            .ReturnsForAnyArgs(chamada => Decidir(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1)!));
        Verificador.ExigirAsync(default!, default, default)
            .ReturnsForAnyArgs(chamada => Decidir(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1)!).Resultado);
        Verificador.RegistrarDesfechoAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
        {
            _registrados.AddRange(PoliticaDeRegistroDeAcesso.Desfecho(
                chamada.ArgAt<IReadOnlyCollection<DecisaoDeAcesso>>(0), chamada.ArgAt<IntencaoDoRegistro>(1)));
            return Task.CompletedTask;
        });
    }

    internal Guid UnidadeDona { get; } = Guid.CreateVersion7();

    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();

    internal IUnidadeDonaDoProcesso Donas { get; } = Substitute.For<IUnidadeDonaDoProcesso>();

    internal IUnidadeDaFaseNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();

    internal IReadOnlyList<RegistroDecisaoAcesso> Registrados => _registrados;

    internal AcessoALeituraDasPublicacoes Servico() => new(Verificador, Donas, Fases);

    internal CenarioDoAcessoAsPublicacoes QueAcompanhaOProcesso(ResultadoDoAcesso desfecho = ResultadoDoAcesso.Permitido)
    {
        _desfechos[(PermissaoSelecao.ProcessosAcompanhar.Codigo, UnidadeDona)] = desfecho;
        return this;
    }

    internal CenarioDoAcessoAsPublicacoes QuePublicaNaUnidade(Guid unidade, ResultadoDoAcesso desfecho = ResultadoDoAcesso.Permitido)
    {
        _desfechos[(PermissaoSelecao.DocumentosDaFasePublicar.Codigo, unidade)] = desfecho;
        return this;
    }

    internal CenarioDoAcessoAsPublicacoes QueConsultaAClassificacaoNaUnidade(Guid unidade, ResultadoDoAcesso desfecho = ResultadoDoAcesso.Permitido)
    {
        _desfechos[(PermissaoSelecao.ClassificacaoConsultar.Codigo, unidade)] = desfecho;
        return this;
    }

    /// <summary>A versão publicada passa a declarar estas fases e etapas, com a unidade e os itens de cada uma.</summary>
    internal void Publicar(IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso> etapas)
    {
        Fases.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns([.. fases.Select(f => DaVersaoPublicada(f, etapas))]);
        foreach (FaseCronograma fase in fases)
        {
            UnidadeDaFase? unidade = UnidadeDaFase.Da(DaVersaoPublicada(fase, etapas));
            IEnumerable<Guid> itens = fase.Produtos.Select(static p => p.Id)
                .Concat(etapas.Where(e => e.FaseCodigo == fase.Codigo).SelectMany(static e => e.Produtos.Select(static p => p.Id)));
            foreach (Guid item in itens)
            {
                Fases.DoItemPrevistoAsync(_processoId, item, Arg.Any<CancellationToken>()).Returns(unidade);
            }
        }
    }

    private static FaseDaVersaoPublicada DaVersaoPublicada(FaseCronograma fase, IReadOnlyList<EtapaProcesso> etapas) => new()
    {
        Id = fase.Id,
        TipoFaseOrigemId = fase.TipoFaseOrigemId,
        Codigo = fase.Codigo,
        TipoFaseNome = fase.Codigo,
        UnidadeResponsavelOrigemId = fase.UnidadeResponsavel?.OrigemId,
        Periodo = new JanelaDeTempo(fase.Inicio, fase.Fim),
        Etapas = [.. etapas.Where(e => e.FaseCodigo == fase.Codigo).Select(static e => new EtapaDaVersaoPublicada(e.Id, e.Nome, new JanelaDeTempo(null, null)))],
        Posicao = new PosicaoDaFaseNoCronograma(fase.Ordem, NoMesmoMomentoDaAnterior: false),
    };

    private DecisaoDeAcesso Decidir(PermissionRequirement requisito, ResourceContext resource) =>
        DecisaoDeAcessoDeTeste.Tomada(
            _desfechos.GetValueOrDefault((requisito.Permissao, resource.UnidadeProprietariaId!.Value), ResultadoDoAcesso.Negado), requisito, resource);
}
