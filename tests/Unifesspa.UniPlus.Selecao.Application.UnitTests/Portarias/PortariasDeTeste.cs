namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As portarias de um processo, em repositórios substitutos, para os testes que escolhem pessoas para as bancas.</summary>
internal sealed class PortariasDeTeste
{
    private static readonly PessoaDaBanca Autora = new("emissor", "quem-cadastra");
    private readonly List<PortariaDeDesignacao> _portarias = [];

    public IPortariaDeDesignacaoRepository Portarias { get; } = Substitute.For<IPortariaDeDesignacaoRepository>();
    public ITermoAssinadoDaBancaRepository Termos { get; } = Substitute.For<ITermoAssinadoDaBancaRepository>();
    public EscolhaNaPortaria Escolhas => new(Portarias, Termos);

    public PortariasDeTeste()
    {
        Portarias.ListarAsync(default, default).ReturnsForAnyArgs(_ => [.. _portarias]);
        Portarias.ListarCitadasAsync(default, default!, default).ReturnsForAnyArgs(
            chamada => Citadas(chamada.ArgAt<IReadOnlyCollection<(Guid PortariaId, PessoaDaBanca Pessoa)>>(1)));
    }

    /// <summary>Uma portaria das análises dadas com a pessoa da conta e o termo dela na situação informada.</summary>
    public (PortariaDeDesignacao Portaria, PessoaDaPortaria Pessoa) ComPessoa(
        Guid processoId, string conta, IReadOnlyList<Guid> analises,
        SituacaoDoArquivoDoCandidato situacao = SituacaoDoArquivoDoCandidato.Verificado, string emissor = "emissor")
    {
        DateOnly hoje = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        PortariaDeDesignacao portaria = PortariaDeDesignacao
            .Cadastrar(processoId, new($"{_portarias.Count + 1}/2026", hoje, analises), hoje).Value!;
        PessoaDaBanca pessoa = new(emissor, conta, "Pessoa de teste");
        TermoAssinadoDaBanca termo = Termo(processoId, portaria.Id, pessoa, situacao);
        PessoaDaPortaria incluida = portaria.Incluir(new(pessoa, termo.Id, analises[0], Autora, DateTimeOffset.UtcNow)).Value!;
        _portarias.Add(portaria);

        Portarias.ObterParaEscolhaAsync(processoId, incluida.Id, Arg.Any<CancellationToken>()).Returns(portaria);
        ResponderPor(processoId, portaria);
        Termos.ObterAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);

        return (portaria, incluida);
    }

    private IReadOnlyList<PortariaCitada> Citadas(IReadOnlyCollection<(Guid PortariaId, PessoaDaBanca Pessoa)> citacoes) =>
        [.. _portarias.Where(p => citacoes.Any(c => c.PortariaId == p.Id))
            .Select(p => new PortariaCitada(p.Id, p.Numero, [.. p.Pessoas
                .Where(x => citacoes.Any(c => c.PortariaId == p.Id && c.Pessoa.EhAMesmaPessoaQue(x.Pessoa)))
                .Select(x => new PessoaCitada(x.Id, new(x.Pessoa.Emissor, x.Pessoa.ContaId)))]))];

    private void ResponderPor(Guid processoId, PortariaDeDesignacao portaria)
    {
        Portarias.ObterAsync(processoId, portaria.Id, Arg.Any<CancellationToken>()).Returns(portaria);
        Portarias.ObterComPessoasDasAnalisesAsync(
            processoId, portaria.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(portaria);
    }

    private static TermoAssinadoDaBanca Termo(
        Guid processoId, Guid portariaId, PessoaDaBanca pessoa, SituacaoDoArquivoDoCandidato situacao)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca
            .IniciarPendente(new(processoId, portariaId, 100, agora.AddHours(1), Autora)).Value!;
        if (situacao == SituacaoDoArquivoDoCandidato.Pendente)
        {
            return termo;
        }

        termo.EnviarParaVerificacao(portariaId, pessoa, "etiqueta", agora);
        Concluir(termo, situacao, agora);

        return termo;
    }

    private static void Concluir(TermoAssinadoDaBanca termo, SituacaoDoArquivoDoCandidato situacao, DateTimeOffset agora)
    {
        if (situacao == SituacaoDoArquivoDoCandidato.Verificado)
        {
            termo.RegistrarVerificado(100, new string('a', 64), agora, termo.ChaveDefinitivaPrevista);
        }
        else if (situacao == SituacaoDoArquivoDoCandidato.Recusado)
        {
            termo.RegistrarRecusa(Enum.GetValues<MotivoDeRecusaDoArquivo>()[0], agora);
        }
    }
}
