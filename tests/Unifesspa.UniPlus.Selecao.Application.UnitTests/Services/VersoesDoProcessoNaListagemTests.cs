namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A proteção do nome de um processo é a classe mais alta entre as versões, e a base legal só vale quando todas a
/// congelaram. Versão que não se lê vale como sensível sem base legal.
/// </summary>
public sealed class VersoesDoProcessoNaListagemTests
{
    private const string BasePessoal = VersoesDoNomeDeTeste.Hipotese;

    private static Guid ProcessoId { get; } = Guid.CreateVersion7();

    [Fact(DisplayName = "Versões mistas: vale a classe mais alta, com a base legal de todas as versões")]
    public async Task VersoesMistas_ValeAMaisAlta()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId,
            VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", BasePessoal), VersoesDoNomeDeTeste.VersaoComNome("SENSIVEL", BasePessoal));

        LeituraDasVersoes leitura = await VersoesDoProcessoNaListagem.LerAsync(ProcessoId, processos, codecs, default);
        (ClassificacaoDeProtecao classificacao, string? baseLegal) = (leitura.ClassificacaoDoNome, leitura.BaseLegalDoNome);

        classificacao.Should().Be(ClassificacaoDeProtecao.Sensivel);
        baseLegal.Should().Be(BasePessoal);
    }

    [Theory(DisplayName = "Versões com identificador respeitam a classe mais alta e a base legal de todas")]
    [InlineData("IDENTIFICADOR", "PESSOAL", true, ClassificacaoDeProtecao.Identificador)]
    [InlineData("PESSOAL", "IDENTIFICADOR", true, ClassificacaoDeProtecao.Identificador)]
    [InlineData("IDENTIFICADOR", "SENSIVEL", true, ClassificacaoDeProtecao.Sensivel)]
    [InlineData("SENSIVEL", "IDENTIFICADOR", true, ClassificacaoDeProtecao.Sensivel)]
    public async Task VersoesComIdentificador_ValeAMaisAlta(string primeira, string segunda, bool comBase, ClassificacaoDeProtecao esperada)
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId,
            VersoesDoNomeDeTeste.VersaoComNome(primeira, BasePessoal), VersoesDoNomeDeTeste.VersaoComNome(segunda, comBase ? BasePessoal : string.Empty));
        LeituraDasVersoes leitura = await VersoesDoProcessoNaListagem.LerAsync(ProcessoId, processos, codecs, default);
        leitura.ClassificacaoDoNome.Should().Be(esperada);
        leitura.BaseLegalDoNome.Should().Be(comBase ? BasePessoal : null);
    }

    [Fact(DisplayName = "Versão ilegível ao lado de uma legível vale como sensível sem base legal")]
    public async Task VersaoIlegivel_ValeComoSensivelSemBaseLegal()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId,
            VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", BasePessoal), VersoesDoNomeDeTeste.VersaoIlegivel());

        LeituraDasVersoes leitura = await VersoesDoProcessoNaListagem.LerAsync(ProcessoId, processos, codecs, default);
        (ClassificacaoDeProtecao classificacao, string? baseLegal) = (leitura.ClassificacaoDoNome, leitura.BaseLegalDoNome);

        (classificacao, baseLegal).Should().Be((ClassificacaoDeProtecao.Sensivel, (string?)null));
    }

    [Fact(DisplayName = "Processo sem versão vale como sensível sem base legal")]
    public async Task SemVersao_ValeComoSensivelSemBaseLegal()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId);

        LeituraDasVersoes leitura = await VersoesDoProcessoNaListagem.LerAsync(ProcessoId, processos, codecs, default);
        (ClassificacaoDeProtecao classificacao, string? baseLegal) = (leitura.ClassificacaoDoNome, leitura.BaseLegalDoNome);

        (classificacao, baseLegal).Should().Be((ClassificacaoDeProtecao.Sensivel, (string?)null));
    }

    [Theory(DisplayName = "A classe do nome entra nos pares, salvo o sensível sem base legal")]
    [InlineData(ClassificacaoDeProtecao.Pessoal, null, true)]
    [InlineData(ClassificacaoDeProtecao.Interno, null, true)]
    [InlineData(ClassificacaoDeProtecao.Sensivel, "CONSENTIMENTO", true)]
    [InlineData(ClassificacaoDeProtecao.Sensivel, null, false)]
    [InlineData(ClassificacaoDeProtecao.Sensivel, " ", false)]
    [InlineData(ClassificacaoDeProtecao.Identificador, "CONSENTIMENTO", true)]
    public void EntraNosPares(ClassificacaoDeProtecao classificacao, string? baseLegal, bool entra) =>
        new LeituraDasVersoes(classificacao, baseLegal, new Dictionary<Guid, IReadOnlyDictionary<Guid, string>>()).NomeEntraNosPares.Should().Be(entra);
}
