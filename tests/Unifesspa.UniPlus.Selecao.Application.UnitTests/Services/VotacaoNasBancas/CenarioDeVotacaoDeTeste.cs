namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um cadastro enviado a uma banca que decide por maioria simples, com quórum de dois votos, em que a presidência desempata e
/// encerra. A pessoa do cenário é integrante e tem as três permissões, salvo as que o teste informar.
/// </summary>
internal sealed record CenarioDeVotacaoDeTeste(CenarioDaConsultaDosCadastros Cenario, CadastroRecebido Cadastro)
{
    internal static CenarioDeVotacaoDeTeste Criar(params PermissaoSelecao[] permissoes) => Criar(BancaQueVota(), permissoes);

    internal static CenarioDeVotacaoDeTeste Criar(BancaDaEtapa banca, params PermissaoSelecao[] permissoes)
    {
        CenarioDaConsultaDosCadastros cenario = new(banca, permissoes.Length > 0
            ? permissoes
            : [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConduzir, PermissaoSelecao.AvaliacoesConsultar]);
        return new(cenario, cenario.Atos.ReceberParaVotar(cenario.Publicar()));
    }

    internal static BancaDaEtapa BancaQueVota() =>
        BancaQueAvaliaCadastrosDeTeste.Criar(tipo: TipoDeBanca.AnaliseDocumental, modo: ModoDeDeliberacao.ColegiadaComVotacao);

    /// <summary>A banca de três titulares e um suplente, com a regra de votação informada.</summary>
    internal static BancaDaEtapa BancaQueVota(
        int quorum, string criterio, string? desempate, string encerramento, string? semUnanimidade = null)
    {
        BancaDaEtapa modelo = BancaQueVota();
        Result<RegraDeDeliberacao> regra = RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, 1,
            new(quorum, criterio, desempate, encerramento, semUnanimidade)));
        regra.IsSuccess.Should().BeTrue();
        return BancaDaEtapa.ReconstruirDosDadosSalvos(modelo.Chave, modelo.Id, modelo.Tipo, regra.Value);
    }

    /// <summary>A integrante e a presidência votam no mesmo sentido, e a presidência encerra a votação.</summary>
    internal async Task<CenarioDeVotacaoDeTeste> DecididaAsync(string sentido = "DESFAVORAVEL")
    {
        (await Cenario.Atos.VotarAsync(Cadastro, sentido)).IsSuccess.Should().BeTrue();
        Cenario.AtuarComo(Cenario.Atos.Presidencia);
        (await Cenario.Atos.VotarAsync(Cadastro, sentido)).IsSuccess.Should().BeTrue();
        (await Cenario.Atos.EncerrarAsync(Cadastro)).IsSuccess.Should().BeTrue();
        Cenario.AtuarComo(Cenario.Atos.Integrante);
        return this;
    }

    /// <summary>A designação de quem pratica o ato termina enquanto ele espera o bloqueio dela.</summary>
    internal void EncerrarADesignacaoDuranteAEspera() => Cenario.Designacoes
        .When(repositorio => repositorio.TravarDaPessoaAsync(Arg.Any<Guid>(), Arg.Any<PessoaDaBanca>(), Arg.Any<CancellationToken>()))
        .Do(_ => Cenario.Designacao = null);

    /// <summary>A integrante vota contra e a vice no sentido informado, e a presidência não vota.</summary>
    internal async Task<CenarioDeVotacaoDeTeste> SemOVotoDaPresidenciaAsync(string daVice = "FAVORAVEL")
    {
        (await Cenario.Atos.VotarAsync(Cadastro, "DESFAVORAVEL")).IsSuccess.Should().BeTrue();
        Cenario.AtuarComo(Cenario.Atos.Vice);
        (await Cenario.Atos.VotarAsync(Cadastro, daVice)).IsSuccess.Should().BeTrue();
        return this;
    }
}
