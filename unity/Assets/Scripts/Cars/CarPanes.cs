// Made by tools/cars/panes.py from the models. Don't change it by hand.
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The windows of each car, in the car's own space: the corners around every one, counted counterclockwise seen from outside, and the way out.
    /// Number k is the part Pane_k of the model. body: the whole car. lower: what's under the windows, all metal. cabin: the room behind them.
    /// </summary>
    public class CarPanes
    {
        public Vector3[][] corners;
        public Vector3[] outward;
        public Bounds body, lower, cabin;

        public static readonly Dictionary<string, CarPanes> Of = new Dictionary<string, CarPanes>
        {
            ["falke"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 0.753f, 0.010f), new Vector3(1.702f, 1.232f, 4.349f)),
                lower = new Bounds(new Vector3(0.000f, 0.509f, 0.010f), new Vector3(1.702f, 0.818f, 4.349f)),
                cabin = new Bounds(new Vector3(0.000f, 1.184f, -0.272f), new Vector3(1.459f, 0.532f, 2.577f)),
                outward = new[] { new Vector3(0.912f, 0.410f, -0.014f), new Vector3(-0.001f, 0.826f, -0.564f), new Vector3(0.001f, 0.864f, 0.504f), new Vector3(-0.909f, 0.416f, -0.031f), new Vector3(-0.905f, 0.425f, 0.033f), new Vector3(0.905f, 0.425f, 0.033f) },
                corners = new[]
                {
                    new[] { new Vector3(0.554f, 1.250f, -0.448f), new Vector3(0.688f, 0.951f, -0.441f), new Vector3(0.698f, 0.928f, -0.470f), new Vector3(0.682f, 0.939f, -1.170f), new Vector3(0.652f, 1.004f, -1.196f), new Vector3(0.553f, 1.230f, -1.028f), new Vector3(0.515f, 1.319f, -0.919f), new Vector3(0.522f, 1.319f, -0.483f) },
                    new[] { new Vector3(0.507f, 0.976f, -1.540f), new Vector3(-0.495f, 0.975f, -1.541f), new Vector3(-0.545f, 1.007f, -1.493f), new Vector3(-0.450f, 1.264f, -1.117f), new Vector3(-0.394f, 1.287f, -1.083f), new Vector3(0.394f, 1.288f, -1.083f), new Vector3(0.454f, 1.257f, -1.128f), new Vector3(0.545f, 0.999f, -1.506f) },
                    new[] { new Vector3(0.565f, 0.965f, 0.935f), new Vector3(0.418f, 1.349f, 0.278f), new Vector3(0.382f, 1.368f, 0.245f), new Vector3(-0.337f, 1.370f, 0.244f), new Vector3(-0.417f, 1.349f, 0.279f), new Vector3(-0.566f, 0.966f, 0.936f), new Vector3(-0.245f, 0.931f, 0.996f), new Vector3(0.519f, 0.938f, 0.982f) },
                    new[] { new Vector3(-0.679f, 0.938f, -1.170f), new Vector3(-0.706f, 0.932f, -0.470f), new Vector3(-0.696f, 0.955f, -0.441f), new Vector3(-0.548f, 1.278f, -0.449f), new Vector3(-0.527f, 1.321f, -0.483f), new Vector3(-0.514f, 1.317f, -0.924f), new Vector3(-0.553f, 1.224f, -1.032f), new Vector3(-0.645f, 1.011f, -1.190f) },
                    new[] { new Vector3(-0.655f, 0.980f, 0.644f), new Vector3(-0.510f, 1.317f, 0.257f), new Vector3(-0.529f, 1.321f, -0.307f), new Vector3(-0.544f, 1.291f, -0.340f), new Vector3(-0.699f, 0.958f, -0.294f), new Vector3(-0.710f, 0.934f, -0.270f), new Vector3(-0.687f, 0.929f, 0.405f), new Vector3(-0.678f, 0.930f, 0.629f) },
                    new[] { new Vector3(0.544f, 1.291f, -0.340f), new Vector3(0.529f, 1.321f, -0.307f), new Vector3(0.510f, 1.317f, 0.257f), new Vector3(0.655f, 0.980f, 0.644f), new Vector3(0.678f, 0.930f, 0.629f), new Vector3(0.687f, 0.929f, 0.405f), new Vector3(0.710f, 0.934f, -0.270f), new Vector3(0.699f, 0.958f, -0.294f) },
                },
            },
            ["kaze"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 0.697f, 0.005f), new Vector3(1.756f, 1.207f, 4.420f)),
                lower = new Bounds(new Vector3(0.000f, 0.464f, 0.005f), new Vector3(1.756f, 0.728f, 4.420f)),
                cabin = new Bounds(new Vector3(0.000f, 1.103f, -0.403f), new Vector3(1.520f, 0.550f, 2.613f)),
                outward = new[] { new Vector3(0.829f, 0.557f, -0.057f), new Vector3(-0.007f, 0.908f, 0.418f), new Vector3(-0.003f, 0.952f, -0.306f), new Vector3(-0.830f, 0.555f, -0.061f), new Vector3(-0.842f, 0.539f, 0.037f), new Vector3(0.842f, 0.539f, 0.037f) },
                corners = new[]
                {
                    new[] { new Vector3(0.635f, 0.989f, -0.993f), new Vector3(0.612f, 1.025f, -0.982f), new Vector3(0.530f, 1.163f, -0.816f), new Vector3(0.534f, 1.176f, -0.633f), new Vector3(0.559f, 1.143f, -0.599f), new Vector3(0.686f, 0.953f, -0.600f), new Vector3(0.702f, 0.926f, -0.633f), new Vector3(0.670f, 0.942f, -0.944f) },
                    new[] { new Vector3(0.388f, 1.282f, 0.082f), new Vector3(0.332f, 1.298f, 0.045f), new Vector3(-0.307f, 1.294f, 0.043f), new Vector3(-0.386f, 1.279f, 0.075f), new Vector3(-0.568f, 0.941f, 0.806f), new Vector3(-0.194f, 0.909f, 0.881f), new Vector3(0.195f, 0.911f, 0.883f), new Vector3(0.567f, 0.948f, 0.810f) },
                    new[] { new Vector3(0.432f, 0.963f, -1.660f), new Vector3(0.120f, 0.953f, -1.689f), new Vector3(-0.419f, 0.959f, -1.663f), new Vector3(-0.484f, 1.030f, -1.442f), new Vector3(-0.432f, 1.197f, -0.925f), new Vector3(-0.382f, 1.208f, -0.891f), new Vector3(0.382f, 1.210f, -0.892f), new Vector3(0.483f, 1.037f, -1.430f) },
                    new[] { new Vector3(-0.634f, 0.989f, -0.993f), new Vector3(-0.667f, 0.943f, -0.958f), new Vector3(-0.703f, 0.928f, -0.619f), new Vector3(-0.687f, 0.953f, -0.600f), new Vector3(-0.563f, 1.139f, -0.600f), new Vector3(-0.535f, 1.178f, -0.632f), new Vector3(-0.530f, 1.164f, -0.817f), new Vector3(-0.611f, 1.024f, -0.982f) },
                    new[] { new Vector3(-0.559f, 1.169f, -0.542f), new Vector3(-0.725f, 0.908f, -0.521f), new Vector3(-0.740f, 0.882f, -0.482f), new Vector3(-0.721f, 0.838f, 0.591f), new Vector3(-0.680f, 0.902f, 0.611f), new Vector3(-0.536f, 1.154f, 0.190f), new Vector3(-0.515f, 1.202f, -0.020f), new Vector3(-0.535f, 1.205f, -0.506f) },
                    new[] { new Vector3(0.721f, 0.838f, 0.591f), new Vector3(0.740f, 0.882f, -0.482f), new Vector3(0.725f, 0.908f, -0.521f), new Vector3(0.559f, 1.169f, -0.542f), new Vector3(0.535f, 1.205f, -0.506f), new Vector3(0.515f, 1.202f, -0.020f), new Vector3(0.536f, 1.154f, 0.190f), new Vector3(0.680f, 0.902f, 0.611f) },
                },
            },
            ["hoshi"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 0.828f, 0.007f), new Vector3(1.814f, 1.367f, 4.424f)),
                lower = new Bounds(new Vector3(0.000f, 0.526f, 0.007f), new Vector3(1.814f, 0.851f, 4.424f)),
                cabin = new Bounds(new Vector3(0.000f, 1.248f, -0.233f), new Vector3(1.553f, 0.594f, 2.507f)),
                outward = new[] { new Vector3(-0.003f, 0.843f, -0.538f), new Vector3(-0.002f, 0.884f, 0.467f), new Vector3(-0.901f, 0.432f, 0.035f), new Vector3(0.901f, 0.432f, 0.035f), new Vector3(-0.900f, 0.433f, -0.046f), new Vector3(0.900f, 0.433f, -0.046f) },
                corners = new[]
                {
                    new[] { new Vector3(0.446f, 1.150f, -1.466f), new Vector3(-0.444f, 1.148f, -1.466f), new Vector3(-0.490f, 1.176f, -1.421f), new Vector3(-0.415f, 1.384f, -1.095f), new Vector3(-0.357f, 1.412f, -1.052f), new Vector3(0.356f, 1.414f, -1.054f), new Vector3(0.413f, 1.389f, -1.092f), new Vector3(0.490f, 1.178f, -1.423f) },
                    new[] { new Vector3(0.415f, 1.447f, 0.245f), new Vector3(0.357f, 1.465f, 0.210f), new Vector3(-0.364f, 1.464f, 0.209f), new Vector3(-0.415f, 1.445f, 0.244f), new Vector3(-0.581f, 1.089f, 0.918f), new Vector3(0.045f, 1.047f, 1.001f), new Vector3(0.544f, 1.073f, 0.953f), new Vector3(0.583f, 1.104f, 0.895f) },
                    new[] { new Vector3(-0.584f, 1.331f, -0.193f), new Vector3(-0.744f, 0.992f, -0.135f), new Vector3(-0.756f, 0.964f, -0.105f), new Vector3(-0.726f, 0.961f, 0.700f), new Vector3(-0.686f, 1.043f, 0.716f), new Vector3(-0.596f, 1.256f, 0.419f), new Vector3(-0.569f, 1.328f, 0.219f), new Vector3(-0.569f, 1.360f, -0.154f) },
                    new[] { new Vector3(0.726f, 0.961f, 0.700f), new Vector3(0.756f, 0.964f, -0.105f), new Vector3(0.744f, 0.992f, -0.135f), new Vector3(0.584f, 1.331f, -0.193f), new Vector3(0.569f, 1.360f, -0.154f), new Vector3(0.569f, 1.328f, 0.219f), new Vector3(0.596f, 1.256f, 0.419f), new Vector3(0.686f, 1.043f, 0.716f) },
                    new[] { new Vector3(-0.708f, 0.984f, -0.968f), new Vector3(-0.751f, 0.967f, -0.293f), new Vector3(-0.727f, 1.018f, -0.271f), new Vector3(-0.571f, 1.341f, -0.290f), new Vector3(-0.557f, 1.366f, -0.318f), new Vector3(-0.537f, 1.368f, -0.705f), new Vector3(-0.563f, 1.291f, -0.920f), new Vector3(-0.608f, 1.189f, -1.000f) },
                    new[] { new Vector3(0.751f, 0.967f, -0.293f), new Vector3(0.708f, 0.984f, -0.968f), new Vector3(0.608f, 1.189f, -1.000f), new Vector3(0.563f, 1.291f, -0.920f), new Vector3(0.537f, 1.368f, -0.705f), new Vector3(0.557f, 1.366f, -0.318f), new Vector3(0.571f, 1.341f, -0.290f), new Vector3(0.727f, 1.018f, -0.271f) },
                },
            },
            ["car_sedan"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 0.829f, -0.000f), new Vector3(2.000f, 1.259f, 4.719f)),
                lower = new Bounds(new Vector3(0.000f, 0.535f, -0.000f), new Vector3(2.000f, 0.871f, 4.719f)),
                cabin = new Bounds(new Vector3(0.000f, 1.223f, -0.364f), new Vector3(1.669f, 0.505f, 2.807f)),
                outward = new[] { new Vector3(0.836f, 0.539f, -0.101f), new Vector3(-0.013f, 0.900f, 0.436f), new Vector3(0.821f, 0.559f, 0.120f), new Vector3(0.867f, 0.498f, -0.021f), new Vector3(-0.003f, 0.922f, -0.387f), new Vector3(-0.842f, 0.531f, -0.101f), new Vector3(-0.826f, 0.551f, 0.116f), new Vector3(-0.865f, 0.501f, -0.024f) },
                corners = new[]
                {
                    new[] { new Vector3(0.690f, 1.126f, -1.285f), new Vector3(0.674f, 1.154f, -1.271f), new Vector3(0.643f, 1.232f, -1.117f), new Vector3(0.631f, 1.270f, -1.011f), new Vector3(0.662f, 1.229f, -0.972f), new Vector3(0.730f, 1.109f, -1.047f), new Vector3(0.740f, 1.088f, -1.077f), new Vector3(0.712f, 1.100f, -1.244f) },
                    new[] { new Vector3(0.652f, 1.051f, 0.887f), new Vector3(0.592f, 1.233f, 0.509f), new Vector3(0.472f, 1.385f, 0.193f), new Vector3(-0.473f, 1.374f, 0.188f), new Vector3(-0.518f, 1.359f, 0.216f), new Vector3(-0.654f, 1.032f, 0.888f), new Vector3(-0.389f, 0.983f, 0.997f), new Vector3(0.222f, 0.981f, 1.019f) },
                    new[] { new Vector3(0.731f, 1.021f, 0.606f), new Vector3(0.762f, 1.012f, 0.434f), new Vector3(0.814f, 1.055f, -0.126f), new Vector3(0.798f, 1.084f, -0.148f), new Vector3(0.642f, 1.319f, -0.174f), new Vector3(0.593f, 1.386f, -0.151f), new Vector3(0.584f, 1.340f, 0.123f), new Vector3(0.690f, 1.082f, 0.601f) },
                    new[] { new Vector3(0.789f, 1.042f, -0.278f), new Vector3(0.757f, 1.068f, -0.971f), new Vector3(0.733f, 1.109f, -0.995f), new Vector3(0.613f, 1.323f, -0.867f), new Vector3(0.588f, 1.378f, -0.593f), new Vector3(0.588f, 1.391f, -0.300f), new Vector3(0.600f, 1.371f, -0.272f), new Vector3(0.775f, 1.068f, -0.236f) },
                    new[] { new Vector3(0.559f, 1.114f, -1.682f), new Vector3(0.299f, 1.089f, -1.741f), new Vector3(-0.165f, 1.085f, -1.748f), new Vector3(-0.566f, 1.120f, -1.661f), new Vector3(-0.494f, 1.378f, -1.048f), new Vector3(-0.438f, 1.393f, -1.011f), new Vector3(0.439f, 1.395f, -1.013f), new Vector3(0.493f, 1.380f, -1.048f) },
                    new[] { new Vector3(-0.631f, 1.270f, -1.012f), new Vector3(-0.643f, 1.232f, -1.115f), new Vector3(-0.672f, 1.158f, -1.266f), new Vector3(-0.690f, 1.125f, -1.285f), new Vector3(-0.706f, 1.103f, -1.265f), new Vector3(-0.739f, 1.087f, -1.076f), new Vector3(-0.729f, 1.108f, -1.046f), new Vector3(-0.661f, 1.229f, -0.973f) },
                    new[] { new Vector3(-0.609f, 1.362f, -0.173f), new Vector3(-0.794f, 1.080f, -0.150f), new Vector3(-0.809f, 1.049f, -0.107f), new Vector3(-0.763f, 1.012f, 0.392f), new Vector3(-0.728f, 1.019f, 0.606f), new Vector3(-0.688f, 1.081f, 0.601f), new Vector3(-0.583f, 1.339f, 0.123f), new Vector3(-0.591f, 1.384f, -0.150f) },
                    new[] { new Vector3(-0.587f, 1.391f, -0.300f), new Vector3(-0.587f, 1.377f, -0.593f), new Vector3(-0.612f, 1.321f, -0.867f), new Vector3(-0.722f, 1.126f, -0.987f), new Vector3(-0.758f, 1.065f, -0.950f), new Vector3(-0.790f, 1.042f, -0.278f), new Vector3(-0.776f, 1.069f, -0.237f), new Vector3(-0.612f, 1.350f, -0.267f) },
                },
            },
            ["car_hatch"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 0.845f, 0.000f), new Vector3(1.973f, 1.309f, 4.149f)),
                lower = new Bounds(new Vector3(0.000f, 0.544f, 0.000f), new Vector3(1.973f, 0.889f, 4.149f)),
                cabin = new Bounds(new Vector3(0.000f, 1.249f, -0.466f), new Vector3(1.637f, 0.520f, 2.961f)),
                outward = new[] { new Vector3(0.899f, 0.438f, -0.012f), new Vector3(0.854f, 0.509f, 0.107f), new Vector3(0.909f, 0.414f, -0.051f), new Vector3(-0.009f, 0.889f, 0.457f), new Vector3(0.001f, 0.446f, -0.895f), new Vector3(-0.916f, 0.400f, -0.045f), new Vector3(-0.896f, 0.443f, -0.022f), new Vector3(-0.865f, 0.492f, 0.100f) },
                corners = new[]
                {
                    new[] { new Vector3(0.755f, 1.107f, -0.263f), new Vector3(0.769f, 1.076f, -0.308f), new Vector3(0.748f, 1.101f, -1.001f), new Vector3(0.733f, 1.130f, -1.035f), new Vector3(0.620f, 1.364f, -0.980f), new Vector3(0.602f, 1.410f, -0.666f), new Vector3(0.598f, 1.425f, -0.329f), new Vector3(0.608f, 1.407f, -0.291f) },
                    new[] { new Vector3(0.731f, 1.056f, 0.550f), new Vector3(0.755f, 1.056f, 0.363f), new Vector3(0.798f, 1.087f, -0.136f), new Vector3(0.781f, 1.123f, -0.170f), new Vector3(0.627f, 1.387f, -0.195f), new Vector3(0.604f, 1.419f, -0.160f), new Vector3(0.602f, 1.370f, 0.091f), new Vector3(0.693f, 1.117f, 0.566f) },
                    new[] { new Vector3(0.646f, 1.293f, -1.101f), new Vector3(0.718f, 1.134f, -1.108f), new Vector3(0.727f, 1.109f, -1.148f), new Vector3(0.695f, 1.149f, -1.399f), new Vector3(0.672f, 1.192f, -1.462f), new Vector3(0.656f, 1.228f, -1.449f), new Vector3(0.641f, 1.272f, -1.357f), new Vector3(0.627f, 1.328f, -1.147f) },
                    new[] { new Vector3(0.640f, 1.081f, 0.845f), new Vector3(0.525f, 1.407f, 0.208f), new Vector3(0.473f, 1.422f, 0.177f), new Vector3(-0.474f, 1.415f, 0.174f), new Vector3(-0.625f, 1.150f, 0.687f), new Vector3(-0.599f, 1.027f, 0.927f), new Vector3(0.117f, 0.999f, 0.994f), new Vector3(0.598f, 1.035f, 0.932f) },
                    new[] { new Vector3(0.515f, 1.126f, -1.926f), new Vector3(-0.515f, 1.126f, -1.927f), new Vector3(-0.530f, 1.167f, -1.906f), new Vector3(-0.451f, 1.312f, -1.834f), new Vector3(-0.096f, 1.321f, -1.830f), new Vector3(0.451f, 1.312f, -1.834f), new Vector3(0.477f, 1.295f, -1.842f), new Vector3(0.530f, 1.167f, -1.906f) },
                    new[] { new Vector3(-0.674f, 1.192f, -1.463f), new Vector3(-0.695f, 1.150f, -1.399f), new Vector3(-0.726f, 1.108f, -1.147f), new Vector3(-0.716f, 1.134f, -1.108f), new Vector3(-0.637f, 1.316f, -1.105f), new Vector3(-0.629f, 1.329f, -1.148f), new Vector3(-0.643f, 1.273f, -1.357f), new Vector3(-0.658f, 1.228f, -1.449f) },
                    new[] { new Vector3(-0.614f, 1.410f, -0.292f), new Vector3(-0.603f, 1.429f, -0.329f), new Vector3(-0.604f, 1.411f, -0.666f), new Vector3(-0.619f, 1.364f, -0.980f), new Vector3(-0.729f, 1.139f, -1.033f), new Vector3(-0.749f, 1.101f, -1.000f), new Vector3(-0.777f, 1.079f, -0.287f), new Vector3(-0.762f, 1.111f, -0.264f) },
                    new[] { new Vector3(-0.631f, 1.383f, -0.195f), new Vector3(-0.788f, 1.102f, -0.166f), new Vector3(-0.794f, 1.084f, -0.137f), new Vector3(-0.755f, 1.056f, 0.343f), new Vector3(-0.731f, 1.055f, 0.550f), new Vector3(-0.690f, 1.127f, 0.552f), new Vector3(-0.605f, 1.371f, 0.091f), new Vector3(-0.606f, 1.420f, -0.161f) },
                },
            },
            ["car_suv"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 0.997f, 0.004f), new Vector3(1.912f, 1.465f, 4.739f)),
                lower = new Bounds(new Vector3(0.000f, 0.625f, 0.004f), new Vector3(1.912f, 1.050f, 4.739f)),
                cabin = new Bounds(new Vector3(0.000f, 1.444f, -0.607f), new Vector3(1.763f, 0.587f, 3.273f)),
                outward = new[] { new Vector3(0.875f, 0.465f, 0.138f), new Vector3(0.923f, 0.383f, -0.037f), new Vector3(0.922f, 0.387f, -0.011f), new Vector3(-0.007f, 0.875f, 0.484f), new Vector3(0.002f, 0.420f, -0.908f), new Vector3(-0.893f, 0.434f, 0.120f), new Vector3(-0.924f, 0.381f, -0.036f), new Vector3(-0.922f, 0.387f, -0.012f) },
                corners = new[]
                {
                    new[] { new Vector3(0.679f, 1.610f, -0.164f), new Vector3(0.667f, 1.555f, 0.100f), new Vector3(0.727f, 1.289f, 0.611f), new Vector3(0.757f, 1.232f, 0.610f), new Vector3(0.796f, 1.217f, 0.418f), new Vector3(0.862f, 1.253f, -0.119f), new Vector3(0.847f, 1.294f, -0.168f), new Vector3(0.703f, 1.575f, -0.194f) },
                    new[] { new Vector3(0.687f, 1.469f, -1.806f), new Vector3(0.672f, 1.522f, -1.615f), new Vector3(0.669f, 1.568f, -1.217f), new Vector3(0.680f, 1.545f, -1.172f), new Vector3(0.784f, 1.295f, -1.179f), new Vector3(0.796f, 1.263f, -1.217f), new Vector3(0.763f, 1.299f, -1.656f), new Vector3(0.708f, 1.416f, -1.811f) },
                    new[] { new Vector3(0.826f, 1.238f, -0.294f), new Vector3(0.812f, 1.250f, -1.050f), new Vector3(0.800f, 1.277f, -1.077f), new Vector3(0.670f, 1.589f, -1.028f), new Vector3(0.665f, 1.609f, -0.692f), new Vector3(0.668f, 1.613f, -0.314f), new Vector3(0.679f, 1.589f, -0.289f), new Vector3(0.811f, 1.276f, -0.263f) },
                    new[] { new Vector3(0.674f, 1.362f, 0.659f), new Vector3(0.514f, 1.657f, 0.123f), new Vector3(-0.516f, 1.651f, 0.119f), new Vector3(-0.571f, 1.632f, 0.152f), new Vector3(-0.698f, 1.246f, 0.847f), new Vector3(-0.665f, 1.197f, 0.937f), new Vector3(-0.221f, 1.160f, 1.010f), new Vector3(0.663f, 1.205f, 0.942f) },
                    new[] { new Vector3(0.577f, 1.289f, -2.221f), new Vector3(-0.578f, 1.289f, -2.224f), new Vector3(-0.597f, 1.340f, -2.200f), new Vector3(-0.515f, 1.512f, -2.120f), new Vector3(0.201f, 1.526f, -2.113f), new Vector3(0.494f, 1.514f, -2.117f), new Vector3(0.544f, 1.484f, -2.131f), new Vector3(0.598f, 1.340f, -2.198f) },
                    new[] { new Vector3(-0.701f, 1.573f, -0.195f), new Vector3(-0.846f, 1.267f, -0.167f), new Vector3(-0.853f, 1.247f, -0.142f), new Vector3(-0.797f, 1.218f, 0.377f), new Vector3(-0.767f, 1.221f, 0.590f), new Vector3(-0.731f, 1.290f, 0.611f), new Vector3(-0.670f, 1.556f, 0.101f), new Vector3(-0.679f, 1.609f, -0.165f) },
                    new[] { new Vector3(-0.709f, 1.416f, -1.811f), new Vector3(-0.764f, 1.299f, -1.656f), new Vector3(-0.796f, 1.263f, -1.217f), new Vector3(-0.784f, 1.295f, -1.179f), new Vector3(-0.681f, 1.546f, -1.171f), new Vector3(-0.670f, 1.569f, -1.217f), new Vector3(-0.673f, 1.522f, -1.615f), new Vector3(-0.688f, 1.469f, -1.806f) },
                    new[] { new Vector3(-0.813f, 1.250f, -1.050f), new Vector3(-0.828f, 1.238f, -0.293f), new Vector3(-0.812f, 1.276f, -0.263f), new Vector3(-0.680f, 1.590f, -0.289f), new Vector3(-0.669f, 1.615f, -0.315f), new Vector3(-0.666f, 1.610f, -0.713f), new Vector3(-0.679f, 1.569f, -1.051f), new Vector3(-0.801f, 1.277f, -1.077f) },
                },
            },
            ["car_van"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 1.200f, 0.000f), new Vector3(2.021f, 1.900f, 5.244f)),
                lower = new Bounds(new Vector3(0.000f, 0.661f, 0.000f), new Vector3(2.021f, 1.121f, 5.244f)),
                cabin = new Bounds(new Vector3(0.000f, 1.676f, 1.179f), new Vector3(2.102f, 0.910f, 1.356f)),
                outward = new[] { new Vector3(0.973f, 0.181f, 0.142f), new Vector3(-0.003f, 0.769f, 0.639f), new Vector3(-0.971f, 0.192f, 0.140f) },
                corners = new[]
                {
                    new[] { new Vector3(0.902f, 1.282f, 1.429f), new Vector3(1.031f, 1.276f, 0.558f), new Vector3(1.030f, 1.301f, 0.530f), new Vector3(0.946f, 1.762f, 0.522f), new Vector3(0.930f, 1.845f, 0.529f), new Vector3(0.886f, 1.833f, 0.843f), new Vector3(0.878f, 1.741f, 1.011f), new Vector3(0.889f, 1.342f, 1.445f) },
                    new[] { new Vector3(0.749f, 2.023f, 0.887f), new Vector3(0.704f, 2.051f, 0.853f), new Vector3(-0.703f, 2.048f, 0.850f), new Vector3(-0.749f, 2.020f, 0.884f), new Vector3(-0.745f, 1.301f, 1.748f), new Vector3(-0.684f, 1.253f, 1.807f), new Vector3(0.242f, 1.231f, 1.837f), new Vector3(0.743f, 1.298f, 1.759f) },
                    new[] { new Vector3(-0.888f, 1.335f, 1.451f), new Vector3(-0.872f, 1.739f, 1.011f), new Vector3(-0.878f, 1.833f, 0.839f), new Vector3(-0.921f, 1.843f, 0.528f), new Vector3(-0.938f, 1.761f, 0.521f), new Vector3(-1.028f, 1.302f, 0.529f), new Vector3(-1.029f, 1.277f, 0.557f), new Vector3(-0.902f, 1.282f, 1.429f) },
                },
            },
            ["car_ambulance"] = new CarPanes
            {
                body = new Bounds(new Vector3(0.000f, 1.200f, 0.000f), new Vector3(2.021f, 1.900f, 5.244f)),
                lower = new Bounds(new Vector3(0.000f, 0.662f, 0.000f), new Vector3(2.021f, 1.125f, 5.244f)),
                cabin = new Bounds(new Vector3(0.000f, 1.677f, 1.179f), new Vector3(2.099f, 0.905f, 1.354f)),
                outward = new[] { new Vector3(0.973f, 0.180f, 0.142f), new Vector3(-0.003f, 0.771f, 0.637f), new Vector3(-0.972f, 0.189f, 0.139f) },
                corners = new[]
                {
                    new[] { new Vector3(0.899f, 1.286f, 1.439f), new Vector3(0.927f, 1.277f, 1.260f), new Vector3(1.030f, 1.276f, 0.557f), new Vector3(1.029f, 1.301f, 0.530f), new Vector3(0.929f, 1.845f, 0.529f), new Vector3(0.885f, 1.832f, 0.843f), new Vector3(0.877f, 1.741f, 1.011f), new Vector3(0.888f, 1.342f, 1.445f) },
                    new[] { new Vector3(0.749f, 2.021f, 0.885f), new Vector3(0.704f, 2.049f, 0.850f), new Vector3(-0.704f, 2.045f, 0.848f), new Vector3(-0.750f, 2.013f, 0.887f), new Vector3(-0.746f, 1.314f, 1.734f), new Vector3(-0.684f, 1.254f, 1.807f), new Vector3(0.326f, 1.235f, 1.836f), new Vector3(0.742f, 1.299f, 1.760f) },
                    new[] { new Vector3(-0.886f, 1.341f, 1.445f), new Vector3(-0.871f, 1.739f, 1.011f), new Vector3(-0.877f, 1.833f, 0.840f), new Vector3(-0.920f, 1.843f, 0.528f), new Vector3(-0.941f, 1.740f, 0.522f), new Vector3(-1.025f, 1.301f, 0.529f), new Vector3(-1.026f, 1.276f, 0.557f), new Vector3(-0.900f, 1.281f, 1.429f) },
                },
            },
        };
    }
}
