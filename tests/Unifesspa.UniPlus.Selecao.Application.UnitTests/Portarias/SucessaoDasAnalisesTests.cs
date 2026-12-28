namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class SucessaoDasAnalisesTests
{
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _unidade = Guid.CreateVersion7();
    private readonly Guid _primeira = Guid.CreateVersion7();
    private readonly Guid _segunda = Guid.CreateVersion7();
    private readonly Guid _outra = Guid.CreateVersion7();

    [Fact(DisplayName = "Retirada a primeira banca, o vínculo e a pessoa passam à banca que identifica a análise")]
    public void PrimeiraBancaRetirada_VinculoPassaASeguinte()
    {
        (PortariaDeDesignacao portaria, PessoaDaPortaria pessoa) = Portaria(_primeira);
        SucessaoDasAnalises sucessao = SucessaoDasAnalises.SemAsBancas([Analise(_unidade, _primeira, _segunda)], [_primeira]);

        sucessao.SemDestino([portaria]).Should().BeEmpty();
        Religar(sucessao, portaria);

        portaria.Analises.Select(a => a.AnaliseId).Should().Equal(_segunda);
        pessoa.AnaliseId.Should().Be(_segunda);
    }

    [Fact(DisplayName = "Análise que acaba entrega a pessoa a outra análise da portaria na mesma unidade")]
    public void AnaliseExtinta_PessoaPassaADaMesmaUnidade()
    {
        (PortariaDeDesignacao portaria, PessoaDaPortaria pessoa) = Portaria(_primeira, _outra);
        SucessaoDasAnalises sucessao = SucessaoDasAnalises.SemAsBancas(
            [Analise(_unidade, _primeira), Analise(_unidade, _outra)], [_primeira]);

        sucessao.SemDestino([portaria]).Should().BeEmpty();
        Religar(sucessao, portaria);

        portaria.Analises.Select(a => a.AnaliseId).Should().Equal(_outra);
        pessoa.AnaliseId.Should().Be(_outra);
    }

    [Fact(DisplayName = "Análise que acaba sem outra na mesma unidade aponta a portaria que tem pessoas")]
    public void AnaliseExtinta_SemOutraDaUnidade_ApontaAPortaria()
    {
        (PortariaDeDesignacao portaria, _) = Portaria(_primeira, _outra);
        SucessaoDasAnalises sucessao = SucessaoDasAnalises.SemAsBancas(
            [Analise(_unidade, _primeira), Analise(Guid.CreateVersion7(), _outra)], [_primeira]);

        sucessao.SemDestino([portaria]).Should().ContainSingle()
            .Which.Should().Match<KeyValuePair<Guid, IReadOnlyList<string>>>(
                par => par.Key == _primeira && par.Value.SequenceEqual(new[] { portaria.Numero }));
    }

    [Fact(DisplayName = "Banca nova declarada antes passa a identificar a análise no vínculo")]
    public void BancaNovaAntes_VinculoPassaAEla()
    {
        (PortariaDeDesignacao portaria, PessoaDaPortaria pessoa) = Portaria(_primeira);
        SucessaoDasAnalises sucessao = new([Analise(_unidade, _primeira)], [Analise(_unidade, _segunda, _primeira)]);

        sucessao.Muda(portaria).Should().BeTrue();
        Religar(sucessao, portaria);

        pessoa.AnaliseId.Should().Be(_segunda);
    }

    private static void Religar(SucessaoDasAnalises sucessao, PortariaDeDesignacao portaria)
    {
        (IReadOnlyList<Guid> analises, IReadOnlyDictionary<Guid, Guid> substitutas) = sucessao.VinculosDepoisDaMudanca(portaria);
        portaria.PassarParaAsAnalises(analises, substitutas);
    }

    private (PortariaDeDesignacao Portaria, PessoaDaPortaria Pessoa) Portaria(params Guid[] analises) =>
        new PortariasDeTeste().ComPessoa(_processo, "pessoa", analises);

    private static AnaliseDoProcesso Analise(Guid unidadeId, params Guid[] bancas) =>
        new(bancas[0], Guid.CreateVersion7(), null, "Análise", TipoDeBanca.AnaliseDocumental, bancas)
        {
            Unidade = new UnidadeDaFase(Guid.CreateVersion7(), unidadeId),
        };
}
